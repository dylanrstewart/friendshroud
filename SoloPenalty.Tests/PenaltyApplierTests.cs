using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class PenaltyApplierTests
{
    private static MemoryWorldSettings World() => new(
        ("enemyDamageFactor", 1.0),
        ("enemyHealthFactor", 1.0),
        ("bossDamageFactor", 1.0),
        ("bossHealthFactor", 1.0),
        ("resourceDropStackAmountFactor", 1.0),
        ("experienceCombatFactor", 1.0),
        ("experienceMiningFactor", 1.0),
        ("experienceExplorationQuestsFactor", 1.0));

    [Fact]
    public void Enter_multiplies_from_the_captured_baseline()
    {
        var world = World();
        world.SetRaw("enemyDamageFactor", 1.2);
        var dir = NewDir();
        var applier = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(applier.TryEnter(new ConfigSnapshot()));
        Assert.Equal(1.8, world["enemyDamageFactor"], 5);
        Assert.Equal(1.5, world["enemyHealthFactor"], 5);
        Assert.Equal(0.5, world["resourceDropStackAmountFactor"], 5);
        Assert.Equal(0.5, world["experienceCombatFactor"], 5);
        Assert.True(File.Exists(CrashJournal.PathFor(dir)));
    }

    [Fact]
    public void Leave_restores_only_values_that_are_still_ours()
    {
        var world = World();
        var dir = NewDir();
        var logs = new List<string>();
        var applier = new PenaltyApplier(world, dir, logs.Add, logs.Add);
        applier.TryEnter(new ConfigSnapshot());
        world.SetRaw("enemyHealthFactor", 3.0); // admin changed it
        Assert.True(applier.TryLeave());
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
        Assert.Equal(3.0, world["enemyHealthFactor"], 5);
        Assert.Contains(logs, l => l.Contains("enemyHealthFactor") && l.Contains("someone else"));
        Assert.False(File.Exists(CrashJournal.PathFor(dir)));
    }

    [Fact]
    public void Missing_setting_is_skipped()
    {
        var world = World();
        world.Miss("experienceMiningFactor");
        var warnings = new List<string>();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, warnings.Add);
        Assert.True(applier.TryEnter(new ConfigSnapshot()));
        Assert.Equal(1.0, world["experienceMiningFactor"], 5);
        Assert.Contains(warnings, w => w.Contains("experienceMiningFactor"));
        Assert.Equal(1.5, world["enemyDamageFactor"], 5);
    }

    [Fact]
    public void Not_ready_does_not_change_values()
    {
        var world = World();
        world.Ready = false;
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.False(applier.TryEnter(new ConfigSnapshot()));
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
        Assert.False(applier.Penalized);
    }

    [Fact]
    public void Unavailable_settings_still_mark_penalized_without_writes()
    {
        var world = World();
        world.Available = false;
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        Assert.True(applier.TryEnter(new ConfigSnapshot()));
        Assert.True(applier.Penalized);
        Assert.Equal(0, world.SetCalls);
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
    }

    [Fact]
    public void Journal_recovery_restores_values_that_are_still_applied()
    {
        var world = World();
        var dir = NewDir();
        var first = new PenaltyApplier(world, dir, _ => { }, _ => { });
        first.TryEnter(new ConfigSnapshot());
        Assert.Equal(1.5, world["enemyDamageFactor"], 5);

        var recovered = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(recovered.TryRecoverJournal());
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
        Assert.False(File.Exists(CrashJournal.PathFor(dir)));
    }

    [Fact]
    public void Journal_recovery_leaves_values_a_restart_already_reset()
    {
        var world = World();
        var dir = NewDir();
        var first = new PenaltyApplier(world, dir, _ => { }, _ => { });
        first.TryEnter(new ConfigSnapshot());
        world.SetRaw("enemyDamageFactor", 1.0); // restart loaded the file
        var recovered = new PenaltyApplier(world, dir, _ => { }, _ => { });
        Assert.True(recovered.TryRecoverJournal());
        Assert.Equal(1.0, world["enemyDamageFactor"], 5);
    }

    [Fact]
    public void Batch_resends_only_on_the_last_set()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        applier.TryEnter(new ConfigSnapshot { LootEnabled = false, XpEnabled = false, IncludeBosses = false });
        Assert.Equal(2, world.Sets.Count);
        Assert.False(world.Sets[0].Resend);
        Assert.True(world.Sets[1].Resend);
    }

    [Fact]
    public void Restore_uses_anyValue()
    {
        var world = World();
        var applier = new PenaltyApplier(world, NewDir(), _ => { }, _ => { });
        applier.TryEnter(new ConfigSnapshot { CombatEnabled = true, IncludeBosses = false, LootEnabled = false, XpEnabled = false });
        world.Sets.Clear();
        applier.TryLeave();
        Assert.All(world.Sets, s => Assert.True(s.AnyValue));
    }

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "solo-penalty-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
