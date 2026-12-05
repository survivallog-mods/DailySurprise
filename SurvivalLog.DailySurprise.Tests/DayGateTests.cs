using System;
using System.Collections.Generic;
using SurvivalLog.DailySurprise;
using Xunit;

namespace SurvivalLog.DailySurprise.Tests;

/// <summary>v1.1.0 等级天数门槛：一阶第 1 天 / 二阶第 7 天 / 三阶第 30 天 / 四阶第 60 天
/// （好运普/稀/史/传、霉运轻/中/重/灾厄同门槛）。引擎侧验证未解锁层权重清零后的层选择与
/// 概率分摊；day 缺省=int.MaxValue 保持旧行为。</summary>
public sealed class DayGateTests
{
    private static EventDef Ev(int id, LuckKind kind, int rarity) => new()
    {
        Id = id,
        Key = "t" + id,
        Kind = kind,
        Rarity = rarity,
        Weight = 1,
    };

    private static DifficultyParams P(LuckKind kind, double[] rarity) => new()
    {
        Tier = 3,
        Good = kind == LuckKind.Good ? 1 : 0,
        Plain = kind == LuckKind.Plain ? 1 : 0,
        Bad = kind == LuckKind.Bad ? 1 : 0,
        GoodRarity = kind == LuckKind.Good ? rarity : new[] { 100d, 0d, 0d, 0d },
        BadRarity = kind == LuckKind.Bad ? rarity : new[] { 100d, 0d, 0d, 0d },
        RewardMult = 1,
        LossMult = 1,
        PityDays = 0,
        PermNegativeCap = 0,
    };

    private static List<EventDef> FourTiers(LuckKind kind)
    {
        var list = new List<EventDef>();
        for (var r = 0; r < 4; r++) list.Add(Ev(101 + r, kind, r));
        return list;
    }

    private sealed class ScriptedRandom : Random
    {
        private readonly double[] _values;
        private int _i;

        public ScriptedRandom(params double[] values) : base(0) => _values = values;

        public override double NextDouble() =>
            _i < _values.Length ? _values[_i++] : throw new InvalidOperationException("script exhausted");
    }

    [Theory]
    [InlineData(LuckKind.Good, 0, 1, true)]
    [InlineData(LuckKind.Good, 1, 6, false)]
    [InlineData(LuckKind.Good, 1, 7, true)]
    [InlineData(LuckKind.Good, 2, 29, false)]
    [InlineData(LuckKind.Good, 2, 30, true)]
    [InlineData(LuckKind.Good, 3, 59, false)]
    [InlineData(LuckKind.Good, 3, 60, true)]
    [InlineData(LuckKind.Bad, 0, 1, true)]
    [InlineData(LuckKind.Bad, 1, 6, false)]
    [InlineData(LuckKind.Bad, 1, 7, true)]
    [InlineData(LuckKind.Bad, 2, 29, false)]
    [InlineData(LuckKind.Bad, 2, 30, true)]
    [InlineData(LuckKind.Bad, 3, 59, false)]
    [InlineData(LuckKind.Bad, 3, 60, true)]
    [InlineData(LuckKind.Plain, 4, 1, true)]
    [InlineData(LuckKind.Good, 9, 1, true)]
    public void IsUnlocked_MatchesDayTable(LuckKind kind, int rarity, int day, bool expected) =>
        Assert.Equal(expected, DayGate.IsUnlocked(kind, rarity, day));

    [Theory]
    [InlineData(LuckKind.Good, 1, 0)]
    [InlineData(LuckKind.Good, 6, 0)]
    [InlineData(LuckKind.Good, 7, 1)]
    [InlineData(LuckKind.Good, 29, 1)]
    [InlineData(LuckKind.Good, 30, 2)]
    [InlineData(LuckKind.Good, 59, 2)]
    [InlineData(LuckKind.Good, 60, 3)]
    [InlineData(LuckKind.Bad, 1, 0)]
    [InlineData(LuckKind.Bad, 6, 0)]
    [InlineData(LuckKind.Bad, 7, 1)]
    [InlineData(LuckKind.Bad, 29, 1)]
    [InlineData(LuckKind.Bad, 30, 2)]
    [InlineData(LuckKind.Bad, 59, 2)]
    [InlineData(LuckKind.Bad, 60, 3)]
    public void Roll_UnlockedTiersOnly_ByDay(LuckKind kind, int day, int expectedRarity)
    {
        var p = P(kind, new[] { 25d, 25d, 25d, 25d });
        var o = LuckEngine.Roll(p, new RollState(), FourTiers(kind), _ => true, _ => false, id => id,
            new ScriptedRandom(0.0, 0.99, 0.0), day);

        Assert.Equal(expectedRarity, o.RarityIndex);
        Assert.Equal(101 + expectedRarity, o.EventId);   // 权重按剩余层分摊后落在最高已解锁层
    }

    [Fact]
    public void Roll_Day1_UnevenWeights_RedistributesInsteadOfEmpty()
    {
        // 好运权重 70/22/7/1：day1 只剩一阶权重 70，0.99 仍落一阶（分摊后必然命中，不落空）
        var p = P(LuckKind.Good, new[] { 70d, 22d, 7d, 1d });
        var o = LuckEngine.Roll(p, new RollState(), FourTiers(LuckKind.Good), _ => true, _ => false, id => id,
            new ScriptedRandom(0.0, 0.99, 0.0), 1);

        Assert.Equal(LuckKind.Good, o.Kind);
        Assert.Equal(0, o.RarityIndex);
        Assert.Equal(101, o.EventId);
        Assert.NotEqual(0, o.EventId);
    }

    [Fact]
    public void Roll_DefaultDay_KeepsAllTiersAvailable()
    {
        // 旧调用方不传 day：四层权重原样参与，0.99 落四阶（行为兼容）
        var p = P(LuckKind.Good, new[] { 25d, 25d, 25d, 25d });
        var o = LuckEngine.Roll(p, new RollState(), FourTiers(LuckKind.Good), _ => true, _ => false, id => id,
            new ScriptedRandom(0.0, 0.99, 0.0));

        Assert.Equal(3, o.RarityIndex);
        Assert.Equal(104, o.EventId);
    }

    [Fact]
    public void Roll_DoesNotMutateDifficultyParamsWeights()
    {
        var p = P(LuckKind.Good, new[] { 70d, 22d, 7d, 1d });
        LuckEngine.Roll(p, new RollState(), FourTiers(LuckKind.Good), _ => true, _ => false, id => id,
            new ScriptedRandom(0.0, 0.0, 0.0), 1);

        Assert.Equal(new[] { 70d, 22d, 7d, 1d }, p.GoodRarity);   // 过滤用副本，不改难度参数
    }
}
