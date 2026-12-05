namespace SurvivalLog.DailySurprise;

/// <summary>等级天数门槛（v1.1.0）：高阶好运/霉运按存档天数解锁，避免开局过早出现高阶奖励或惩罚。
/// 下标与稀有度层一致：好运 0..3=普/稀/史/传，霉运 0..3=轻/中/重/灾厄；平淡层不受门槛约束。
/// 口径：第 N 天当天即解锁（day >= 门槛）；未解锁层的权重由 LuckEngine 在稀有度掷骰前清零，
/// 剩余层按原权重比例重新归一化（概率分摊，不会因锁层让好运空过）。</summary>
public static class DayGate
{
    private static readonly int[] s_goodMinDays = { 1, 7, 30, 60 };
    private static readonly int[] s_badMinDays = { 1, 7, 30, 60 };

    /// <summary>该等级最早出现的存档天数（未知档/越界下标按第 1 天，保持原行为）。</summary>
    public static int MinDay(LuckKind kind, int rarity) =>
        kind switch
        {
            LuckKind.Good => At(s_goodMinDays, rarity),
            LuckKind.Bad => At(s_badMinDays, rarity),
            _ => 1,
        };

    /// <summary>day=存档当前天数（灾前天数照算）。</summary>
    public static bool IsUnlocked(LuckKind kind, int rarity, int day) => day >= MinDay(kind, rarity);

    private static int At(int[] table, int rarity) =>
        rarity >= 0 && rarity < table.Length ? table[rarity] : 1;
}
