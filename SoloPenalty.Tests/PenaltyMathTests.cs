using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class PenaltyMathTests
{
    [Fact]
    public void Multiplier_is_relative_to_the_baseline()
    {
        Assert.Equal(1.5, PenaltyMath.Apply(1.0, 1.5));
        Assert.Equal(0.75, PenaltyMath.Apply(1.5, 0.5));
        Assert.Equal(3.0, PenaltyMath.Apply(2.0, 1.5));
    }

    [Fact]
    public void Default_config_manages_combat_boss_loot_and_xp()
    {
        var names = PenaltyMath.ManagedSettings(new ConfigSnapshot()).Select(s => s.Name).ToArray();
        Assert.Equal(
        [
            "enemyDamageFactor",
            "enemyHealthFactor",
            "bossHealthFactor",
            "bossDamageFactor",
            "resourceDropStackAmountFactor",
            "experienceCombatFactor",
            "experienceMiningFactor",
            "experienceExplorationQuestsFactor",
            "shroudTimeFactor",
        ], names);
    }

    [Fact]
    public void Toggles_drop_their_settings()
    {
        var cfg = new ConfigSnapshot
        {
            CombatEnabled = true,
            IncludeBosses = false,
            LootEnabled = false,
            XpEnabled = false,
            ShroudTimerEnabled = false,
        };
        var names = PenaltyMath.ManagedSettings(cfg).Select(s => s.Name).ToArray();
        Assert.Equal(["enemyDamageFactor", "enemyHealthFactor", "bossDamageFactor"], names);
    }
}
