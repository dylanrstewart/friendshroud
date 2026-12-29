namespace SoloPenalty;

public static class PenaltyMath
{
    public const string BossDamageSetting = "bossDamageFactor";
    public const string ShroudTimeSetting = "shroudTimeFactor";

    /// <summary>
    /// Documented vanilla flame-base Shroud time, in seconds, before <c>shroudTimeFactor</c>.
    /// Lab reads: flame 3 = 420, flame 4 = 480, flame 7 = 660, so base 240 and +60 per flame level.
    /// <c>flameLevelMax</c> is 20, so the unscaled maximum is 240 + 60 * 20 = 1440 seconds.
    /// </summary>
    public const int VanillaFogBaseSeconds = 240;
    public const int VanillaFogPerFlameLevelSeconds = 60;
    public const int VanillaFlameLevelMax = 20;
    public const int VanillaUnscaledShroudSecondsAtMaxFlame =
        VanillaFogBaseSeconds + VanillaFogPerFlameLevelSeconds * VanillaFlameLevelMax;

    public static double Apply(double baseline, double multiplier) => baseline * multiplier;

    /// <summary>
    /// Group boss-damage multiplier: min(cap, 1 + step * (playerCount - 1)) while playerCount &gt;= 1.
    /// Callers must not apply this at 1 player when the solo boss-damage penalty is in effect.
    /// </summary>
    public static double GroupBossDamageMultiplier(int playerCount, double step, double cap)
    {
        if (playerCount < 1) return 1.0;
        var raw = 1.0 + step * (playerCount - 1);
        return Math.Min(cap, raw);
    }

    /// <summary>
    /// Solo penalty applies only with exactly 1 player online, and only when that player is the
    /// highest level recorded on the server. A player below that highest level is not penalized.
    /// </summary>
    public static bool IsSolo(int playerCount, ConfigSnapshot cfg, bool soloPlayerIsHighest = true) =>
        cfg.Enabled && playerCount == 1 && soloPlayerIsHighest;

    /// <summary>
    /// Target multiplier for each setting this mod may change at <paramref name="playerCount"/>.
    /// 1.0 means restore the captured baseline. Boss damage uses the solo penalty only at 1 player,
    /// and the group scale only at 2 or more.
    /// </summary>
    public static IReadOnlyList<(string Name, double Multiplier)> TargetMultipliers(int playerCount, ConfigSnapshot cfg, bool soloPlayerIsHighest = true)
    {
        var solo = IsSolo(playerCount, cfg, soloPlayerIsHighest);
        var list = new List<(string, double)>();

        if (cfg.CombatEnabled)
        {
            list.Add(("enemyDamageFactor", solo ? cfg.EnemyDamageMultiplier : 1.0));
            list.Add(("enemyHealthFactor", solo ? cfg.EnemyHealthMultiplier : 1.0));
            if (cfg.IncludeBosses)
                list.Add(("bossHealthFactor", BossHealthMultiplier(playerCount, cfg, solo)));
        }

        list.Add((BossDamageSetting, BossDamageMultiplier(playerCount, cfg, solo)));

        if (cfg.LootEnabled)
            list.Add(("resourceDropStackAmountFactor", solo ? cfg.LootMultiplier : 1.0));
        if (cfg.XpEnabled)
        {
            list.Add(("experienceCombatFactor", solo ? cfg.CombatXpMultiplier : 1.0));
            list.Add(("experienceMiningFactor", solo ? cfg.MiningXpMultiplier : 1.0));
            list.Add(("experienceExplorationQuestsFactor", solo ? cfg.ExplorationQuestsXpMultiplier : 1.0));
        }

        if (cfg.ShroudTimerEnabled)
            list.Add((ShroudTimeSetting, 1.0));

        return list;
    }

    /// <summary>
    /// Factor that makes the unscaled flame-base Shroud time at max flame equal <paramref name="maxMinutes"/>.
    /// The game stores <c>shroudTimeFactor</c>, not minutes. Default 1 minute is 60 / 1440.
    /// </summary>
    public static double ShroudTimeFactorForMinutes(double maxMinutes, int unscaledSecondsAtMaxFlame = VanillaUnscaledShroudSecondsAtMaxFlame)
    {
        if (unscaledSecondsAtMaxFlame <= 0) return 1.0;
        return (maxMinutes * 60.0) / unscaledSecondsAtMaxFlame;
    }

    /// <summary>
    /// At exactly 1 player, cap the captured baseline. At 0 or 2+ players, restore the baseline.
    /// Never raise a baseline that is already shorter.
    /// </summary>
    public static double ShroudTimeFactorTarget(int playerCount, ConfigSnapshot cfg, double baseline, int unscaledSecondsAtMaxFlame = VanillaUnscaledShroudSecondsAtMaxFlame, bool soloPlayerIsHighest = true)
    {
        if (!IsSolo(playerCount, cfg, soloPlayerIsHighest) || !cfg.ShroudTimerEnabled) return baseline;
        var cap = ShroudTimeFactorForMinutes(cfg.ShroudTimerMaxMinutes, unscaledSecondsAtMaxFlame);
        return Math.Min(baseline, cap);
    }

    public static double BossDamageMultiplier(int playerCount, ConfigSnapshot cfg, bool? solo = null, bool soloPlayerIsHighest = true)
    {
        if (!cfg.Enabled || playerCount <= 0) return 1.0;

        var isSolo = solo ?? IsSolo(playerCount, cfg, soloPlayerIsHighest);
        if (playerCount == 1)
        {
            if (isSolo && cfg.CombatEnabled && cfg.IncludeBosses)
                return cfg.BossDamageMultiplier;
            return 1.0;
        }

        if (playerCount >= 2 && cfg.GroupBossDamageEnabled)
            return GroupBossDamageMultiplier(playerCount, cfg.GroupBossDamageStep, cfg.GroupBossDamageCap);

        return 1.0;
    }

    /// <summary>
    /// Solo boss health applies only at 1 player who is the highest recorded level.
    /// At 2 or more the captured baseline is restored.
    /// </summary>
    public static double BossHealthMultiplier(int playerCount, ConfigSnapshot cfg, bool? solo = null, bool soloPlayerIsHighest = true)
    {
        if (!cfg.Enabled || playerCount != 1) return 1.0;
        var isSolo = solo ?? IsSolo(playerCount, cfg, soloPlayerIsHighest);
        if (isSolo && cfg.CombatEnabled && cfg.IncludeBosses)
            return cfg.BossHealthMultiplier;
        return 1.0;
    }

    public static IReadOnlyList<(string Name, double Multiplier)> ManagedSettings(ConfigSnapshot cfg) =>
        TargetMultipliers(1, cfg)
            .Concat(TargetMultipliers(2, cfg))
            .Concat(cfg.ShroudTimerEnabled ? [(ShroudTimeSetting, 1.0)] : [])
            .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
}
