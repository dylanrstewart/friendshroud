namespace SoloPenalty;

/// <summary>A copy of the running config with no Kiln types, for the state machine and the applier.</summary>
public sealed class ConfigSnapshot
{
    public bool Enabled { get; init; } = true;
    public int MinPlayers { get; init; } = 2;
    public int GraceSeconds { get; init; }
    public bool CombatEnabled { get; init; } = true;
    public double EnemyDamageMultiplier { get; init; } = 1.5;
    public double EnemyHealthMultiplier { get; init; } = 1.5;
    public bool IncludeBosses { get; init; } = true;
    public double BossDamageMultiplier { get; init; } = 2.0;
    public double BossHealthMultiplier { get; init; } = 4.0;
    public bool GroupBossDamageEnabled { get; init; } = true;
    public double GroupBossDamageStep { get; init; } = 0.15;
    public double GroupBossDamageCap { get; init; } = 2.0;
    public bool ShroudTimerEnabled { get; init; } = true;
    public double ShroudTimerMaxMinutes { get; init; } = 1.0;
    public bool LootEnabled { get; init; } = true;
    public double LootMultiplier { get; init; } = 0.5;
    public bool XpEnabled { get; init; } = true;
    public double CombatXpMultiplier { get; init; } = 0.5;
    public double MiningXpMultiplier { get; init; } = 0.5;
    public double ExplorationQuestsXpMultiplier { get; init; } = 0.5;
    public bool ChatEnabled { get; init; } = true;
    public string SoloMessage { get; init; } =
        "Solo penalty active: enemies are stronger, loot and XP are reduced. Normal rates return when another player joins.";
    public string RestoredMessage { get; init; } = "Normal rates restored.";

    public static ConfigSnapshot From(SoloPenaltyConfig cfg) => new()
    {
        Enabled = cfg.Enabled,
        MinPlayers = cfg.MinPlayers,
        GraceSeconds = cfg.GraceSeconds,
        CombatEnabled = cfg.Combat.Enabled,
        EnemyDamageMultiplier = cfg.Combat.EnemyDamageMultiplier,
        EnemyHealthMultiplier = cfg.Combat.EnemyHealthMultiplier,
        IncludeBosses = cfg.Combat.IncludeBosses,
        BossDamageMultiplier = cfg.Combat.BossDamageMultiplier,
        BossHealthMultiplier = cfg.Combat.BossHealthMultiplier,
        GroupBossDamageEnabled = cfg.GroupBossDamage.Enabled,
        GroupBossDamageStep = cfg.GroupBossDamage.PerPlayerStep,
        GroupBossDamageCap = cfg.GroupBossDamage.Cap,
        ShroudTimerEnabled = cfg.ShroudTimer.Enabled,
        ShroudTimerMaxMinutes = cfg.ShroudTimer.MaxMinutes,
        LootEnabled = cfg.Loot.Enabled,
        LootMultiplier = cfg.Loot.LootMultiplier,
        XpEnabled = cfg.Xp.Enabled,
        CombatXpMultiplier = cfg.Xp.CombatXpMultiplier,
        MiningXpMultiplier = cfg.Xp.MiningXpMultiplier,
        ExplorationQuestsXpMultiplier = cfg.Xp.ExplorationQuestsXpMultiplier,
        ChatEnabled = cfg.Chat.Enabled,
        SoloMessage = cfg.Chat.SoloMessage ?? "",
        RestoredMessage = cfg.Chat.RestoredMessage ?? "",
    };

    public string Format(string template, int count) =>
        (template ?? "")
            .Replace("{count}", count.ToString(), StringComparison.Ordinal)
            .Replace("{minPlayers}", MinPlayers.ToString(), StringComparison.Ordinal);
}
