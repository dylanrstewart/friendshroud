namespace SoloPenalty;

public static class PenaltyMath
{
    public static double Apply(double baseline, double multiplier) => baseline * multiplier;

    public static IReadOnlyList<(string Name, double Multiplier)> ManagedSettings(ConfigSnapshot cfg)
    {
        var list = new List<(string, double)>();
        if (cfg.CombatEnabled)
        {
            list.Add(("enemyDamageFactor", cfg.EnemyDamageMultiplier));
            list.Add(("enemyHealthFactor", cfg.EnemyHealthMultiplier));
            if (cfg.IncludeBosses)
            {
                list.Add(("bossDamageFactor", cfg.BossDamageMultiplier));
                list.Add(("bossHealthFactor", cfg.BossHealthMultiplier));
            }
        }
        if (cfg.LootEnabled)
            list.Add(("resourceDropStackAmountFactor", cfg.LootMultiplier));
        if (cfg.XpEnabled)
        {
            list.Add(("experienceCombatFactor", cfg.CombatXpMultiplier));
            list.Add(("experienceMiningFactor", cfg.MiningXpMultiplier));
            list.Add(("experienceExplorationQuestsFactor", cfg.ExplorationQuestsXpMultiplier));
        }
        return list;
    }
}
