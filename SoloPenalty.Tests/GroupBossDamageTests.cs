using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class GroupBossDamageTests
{
    [Theory]
    [InlineData(1, 1.00)]
    [InlineData(2, 1.15)]
    [InlineData(4, 1.45)]
    [InlineData(8, 2.00)]
    public void Formula_matches_the_chosen_step_and_cap(int players, double expected)
    {
        Assert.Equal(expected, PenaltyMath.GroupBossDamageMultiplier(players, 0.15, 2.0), 5);
    }

    [Fact]
    public void Cap_stops_growth_at_two()
    {
        Assert.Equal(2.0, PenaltyMath.GroupBossDamageMultiplier(8, 0.15, 2.0), 5);
        Assert.Equal(2.0, PenaltyMath.GroupBossDamageMultiplier(16, 0.15, 2.0), 5);
        Assert.True(PenaltyMath.GroupBossDamageMultiplier(7, 0.15, 2.0) < 2.0);
    }

    [Fact]
    public void Zero_players_uses_baseline()
    {
        Assert.Equal(1.0, PenaltyMath.BossDamageMultiplier(0, new ConfigSnapshot()), 5);
    }

    [Fact]
    public void One_player_uses_solo_penalty_not_group_scale()
    {
        var cfg = new ConfigSnapshot();
        Assert.Equal(2.0, PenaltyMath.BossDamageMultiplier(1, cfg), 5);
        Assert.Equal(4.0, PenaltyMath.BossHealthMultiplier(1, cfg), 5);
        Assert.NotEqual(
            PenaltyMath.GroupBossDamageMultiplier(1, cfg.GroupBossDamageStep, cfg.GroupBossDamageCap),
            PenaltyMath.BossDamageMultiplier(1, cfg));
    }

    [Fact]
    public void Two_or_more_players_use_group_scale_not_solo_penalty()
    {
        var cfg = new ConfigSnapshot { MinPlayers = 3 };
        Assert.Equal(1.15, PenaltyMath.BossDamageMultiplier(2, cfg), 5);
        Assert.Equal(1.45, PenaltyMath.BossDamageMultiplier(4, cfg), 5);
        Assert.NotEqual(2.0, PenaltyMath.BossDamageMultiplier(2, cfg));
        Assert.Equal(1.0, PenaltyMath.BossHealthMultiplier(2, cfg), 5);
    }

    [Fact]
    public void Solo_then_group_does_not_stack_on_the_live_value()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        var cfg = new ConfigSnapshot();

        Assert.True(applier.TrySync(1, cfg));
        Assert.Equal(2.0, world["bossDamageFactor"], 5);
        Assert.Equal(4.0, world["bossHealthFactor"], 5);
        Assert.Equal(1.5, world["enemyDamageFactor"], 5);

        Assert.True(applier.TrySync(2, cfg));
        Assert.Equal(1.15, world["bossDamageFactor"], 5);
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
        Assert.Equal(1.0, world["bossHealthFactor"], 5);

        Assert.True(applier.TrySync(4, cfg));
        Assert.Equal(1.45, world["bossDamageFactor"], 5);

        Assert.True(applier.TrySync(8, cfg));
        Assert.Equal(2.0, world["bossDamageFactor"], 5);

        Assert.True(applier.TrySync(0, cfg));
        Assert.Equal(1.0, world["bossDamageFactor"], 5);
        Assert.False(applier.HasOverrides);
    }

    [Fact]
    public void Group_scale_uses_captured_baseline_not_one()
    {
        var world = World();
        world.SetRaw("bossDamageFactor", 1.2);
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(2, new ConfigSnapshot()));
        Assert.Equal(1.38, world["bossDamageFactor"], 5);
    }

    [Fact]
    public void Journal_records_group_scaled_boss_damage()
    {
        var world = World();
        var dir = NewDir();
        var applier = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(applier.TrySync(4, new ConfigSnapshot()));
        var journal = CrashJournal.TryRead(dir);
        Assert.NotNull(journal);
        Assert.True(journal!.GroupScaled);
        Assert.Equal(4, journal.PlayerCount);
        Assert.Equal(1.0, journal.Baseline["bossDamageFactor"], 5);
        Assert.Equal(1.45, journal.Applied["bossDamageFactor"], 5);

        var recovered = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(recovered.TryRecoverJournal());
        Assert.Equal(1.0, world["bossDamageFactor"], 5);
    }

    [Fact]
    public void Solo_boss_defaults_are_relative_to_the_captured_baseline()
    {
        var world = World();
        world.SetRaw("bossDamageFactor", 1.2);
        world.SetRaw("bossHealthFactor", 1.3);
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(1, new ConfigSnapshot()));
        Assert.Equal(2.4, world["bossDamageFactor"], 5);
        Assert.Equal(5.2, world["bossHealthFactor"], 5);
        Assert.Equal(1.5, world["enemyDamageFactor"], 5);
        Assert.Equal(1.5, world["enemyHealthFactor"], 5);
    }

    [Fact]
    public void Leaving_solo_restores_boss_health_and_uses_the_group_damage_scale()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        var cfg = new ConfigSnapshot { MinPlayers = 3 };

        Assert.True(applier.TrySync(1, cfg));
        Assert.Equal(2.0, world["bossDamageFactor"], 5);
        Assert.Equal(4.0, world["bossHealthFactor"], 5);

        Assert.True(applier.TrySync(2, cfg));
        Assert.Equal(1.0, world["bossHealthFactor"], 5);
        Assert.Equal(1.15, world["bossDamageFactor"], 5);
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
        Assert.Equal(1.0, world["enemyHealthFactor"], 5);
    }

    [Fact]
    public void Disabled_group_toggle_leaves_boss_damage_at_baseline_for_a_group()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        var cfg = new ConfigSnapshot { GroupBossDamageEnabled = false };
        Assert.True(applier.TrySync(4, cfg));
        Assert.Equal(1.0, world["bossDamageFactor"], 5);
    }

    private static MemoryWorldSettings World() => new(
        ("enemyDamageFactor", 1.0),
        ("enemyHealthFactor", 1.0),
        ("bossDamageFactor", 1.0),
        ("bossHealthFactor", 1.0),
        ("resourceDropStackAmountFactor", 1.0),
        ("experienceCombatFactor", 1.0),
        ("experienceMiningFactor", 1.0),
        ("experienceExplorationQuestsFactor", 1.0));

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "solo-penalty-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
