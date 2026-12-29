using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class SoloHighestLevelTests
{
    [Fact]
    public void Solo_below_highest_restores_enemy_loot_xp_boss_and_shroud()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        var cfg = new ConfigSnapshot();

        Assert.True(applier.TrySync(1, cfg, soloPlayerIsHighest: true));
        Assert.Equal(1.5, world["enemyDamageFactor"], 5);
        Assert.Equal(0.5, world["experienceCombatFactor"], 5);
        Assert.Equal(2.0, world["bossDamageFactor"], 5);
        Assert.Equal(4.0, world["bossHealthFactor"], 5);
        Assert.Equal(60.0 / 1440.0, world["shroudTimeFactor"], 8);

        Assert.True(applier.TrySync(1, cfg, soloPlayerIsHighest: false));
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
        Assert.Equal(1.0, world["enemyHealthFactor"], 5);
        Assert.Equal(1.0, world["resourceDropStackAmountFactor"], 5);
        Assert.Equal(1.0, world["experienceCombatFactor"], 5);
        Assert.Equal(1.0, world["experienceMiningFactor"], 5);
        Assert.Equal(1.0, world["experienceExplorationQuestsFactor"], 5);
        Assert.Equal(1.0, world["bossDamageFactor"], 5);
        Assert.Equal(1.0, world["bossHealthFactor"], 5);
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);
        Assert.False(applier.Penalized);
    }

    [Fact]
    public void Solo_who_is_highest_still_gets_the_penalty()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(1, new ConfigSnapshot(), soloPlayerIsHighest: true));
        Assert.True(applier.Penalized);
        Assert.Equal(1.5, world["enemyDamageFactor"], 5);
        Assert.Equal(0.5, world["resourceDropStackAmountFactor"], 5);
    }

    private static MemoryWorldSettings World() => new(
        ("enemyDamageFactor", 1.0),
        ("enemyHealthFactor", 1.0),
        ("bossDamageFactor", 1.0),
        ("bossHealthFactor", 1.0),
        ("resourceDropStackAmountFactor", 1.0),
        ("experienceCombatFactor", 1.0),
        ("experienceMiningFactor", 1.0),
        ("experienceExplorationQuestsFactor", 1.0),
        ("shroudTimeFactor", 1.0));

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "solo-penalty-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
