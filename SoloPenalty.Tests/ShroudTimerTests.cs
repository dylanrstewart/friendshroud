using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class ShroudTimerTests
{
    [Fact]
    public void One_minute_is_the_factor_for_sixty_seconds_at_max_flame()
    {
        Assert.Equal(1440, PenaltyMath.VanillaUnscaledShroudSecondsAtMaxFlame);
        Assert.Equal(60.0 / 1440.0, PenaltyMath.ShroudTimeFactorForMinutes(1.0), 8);
    }

    [Fact]
    public void Cap_applies_only_at_exactly_one_player()
    {
        var cfg = new ConfigSnapshot();
        Assert.Equal(60.0 / 1440.0, PenaltyMath.ShroudTimeFactorTarget(1, cfg, 1.0), 8);
        Assert.Equal(1.0, PenaltyMath.ShroudTimeFactorTarget(2, cfg, 1.0), 8);
        Assert.Equal(1.0, PenaltyMath.ShroudTimeFactorTarget(4, cfg, 1.0), 8);
        Assert.Equal(1.0, PenaltyMath.ShroudTimeFactorTarget(0, cfg, 1.0), 8);
        Assert.Equal(1.0, PenaltyMath.ShroudTimeFactorTarget(1, cfg, 1.0, soloPlayerIsHighest: false), 8);
    }

    [Fact]
    public void Cap_does_not_raise_a_baseline_that_is_already_shorter()
    {
        var cfg = new ConfigSnapshot();
        Assert.Equal(0.02, PenaltyMath.ShroudTimeFactorTarget(1, cfg, 0.02), 8);
    }

    [Fact]
    public void One_player_gets_the_capped_factor_and_zero_or_two_restore_baseline()
    {
        var world = World();
        var dir = NewDir();
        var applier = new PenaltyApplier(world, dir, _ => { }, _ => { });
        var cfg = new ConfigSnapshot();

        Assert.True(applier.TrySync(1, cfg));
        Assert.Equal(60.0 / 1440.0, world["shroudTimeFactor"], 8);
        var journal = CrashJournal.TryRead(dir);
        Assert.NotNull(journal);
        Assert.Equal(1.0, journal!.Baseline["shroudTimeFactor"], 8);
        Assert.Equal(60.0 / 1440.0, journal.Applied["shroudTimeFactor"], 8);

        Assert.True(applier.TrySync(2, cfg));
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);

        Assert.True(applier.TrySync(1, cfg));
        Assert.Equal(60.0 / 1440.0, world["shroudTimeFactor"], 8);

        Assert.True(applier.TrySync(0, cfg));
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);
    }

    [Fact]
    public void Two_players_leave_the_baseline_uncapped()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(2, new ConfigSnapshot()));
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);
    }

    [Fact]
    public void Restore_leaves_a_shroud_factor_someone_else_changed()
    {
        var world = World();
        var logs = new List<string>();
        var applier = new PenaltyApplier(world, NewDir(), logs.Add, logs.Add);
        Assert.True(applier.TrySync(1, new ConfigSnapshot()));
        world.SetRaw("shroudTimeFactor", 1.5);
        Assert.True(applier.TrySync(0, new ConfigSnapshot()));
        Assert.Equal(1.5, world["shroudTimeFactor"], 8);
        Assert.Contains(logs, l => l.Contains("shroudTimeFactor") && l.Contains("someone else"));
    }

    [Fact]
    public void Restore_at_two_players_leaves_a_shroud_factor_someone_else_changed()
    {
        var world = World();
        var logs = new List<string>();
        var applier = new PenaltyApplier(world, NewDir(), logs.Add, logs.Add);
        Assert.True(applier.TrySync(1, new ConfigSnapshot()));
        world.SetRaw("shroudTimeFactor", 1.5);
        Assert.True(applier.TrySync(2, new ConfigSnapshot()));
        Assert.Equal(1.5, world["shroudTimeFactor"], 8);
        Assert.Contains(logs, l => l.Contains("shroudTimeFactor") && l.Contains("someone else"));
    }

    [Fact]
    public void Disabled_toggle_leaves_the_baseline()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(1, new ConfigSnapshot { ShroudTimerEnabled = false }));
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);
    }

    [Fact]
    public void Turning_the_toggle_off_restores_the_baseline()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(1, new ConfigSnapshot()));
        Assert.Equal(60.0 / 1440.0, world["shroudTimeFactor"], 8);
        Assert.True(applier.TrySync(1, new ConfigSnapshot { ShroudTimerEnabled = false }));
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);
    }

    [Fact]
    public void Configured_minutes_set_the_matching_factor()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TrySync(1, new ConfigSnapshot { ShroudTimerMaxMinutes = 2.0 }));
        Assert.Equal(120.0 / 1440.0, world["shroudTimeFactor"], 8);
    }

    [Fact]
    public void Journal_recovery_restores_a_capped_shroud_factor()
    {
        var world = World();
        var dir = NewDir();
        var first = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(first.TrySync(1, new ConfigSnapshot()));
        Assert.Equal(60.0 / 1440.0, world["shroudTimeFactor"], 8);

        var recovered = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(recovered.TryRecoverJournal());
        Assert.Equal(1.0, world["shroudTimeFactor"], 8);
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
