using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class CatchUpTrackerTests
{
    private static CatchUpIdentity Ada => new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), 1, "Ada");
    private static CatchUpIdentity Bob => new(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), 2, "Bob");
    private static CatchUpIdentity Cara => new(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), 3, "Cara");

    [Fact]
    public void Unknown_player_has_no_recorded_level()
    {
        var tracker = new CatchUpTracker(NewDir());
        Assert.Null(tracker.SeenLevel(Ada));
        Assert.Equal(CatchUpRecord.StartingHighestLevel, tracker.HighestLevel);
    }

    [Fact]
    public void Login_behind_sends_receiving_notice()
    {
        var tracker = new CatchUpTracker(NewDir());
        Assert.Equal(CatchUpNotice.None, tracker.OnLogin(Ada, 10));
        Assert.Equal(CatchUpNotice.Receiving, tracker.OnLogin(Bob, 8));
        Assert.True(tracker.IsReceiving(Bob));
        Assert.False(tracker.IsReceiving(Ada));
    }

    [Fact]
    public void One_level_behind_does_not_get_catch_up()
    {
        var tracker = new CatchUpTracker(NewDir());
        tracker.OnLogin(Ada, 10);
        Assert.Equal(CatchUpNotice.None, tracker.OnLogin(Bob, 9));
        Assert.False(tracker.ShouldGrant(Bob, 9, withheld: false, questSource: false, amount: 40));
    }

    [Fact]
    public void Catching_up_sends_the_ended_notice_once()
    {
        var tracker = new CatchUpTracker(NewDir());
        tracker.OnLogin(Ada, 10);
        tracker.OnLogin(Bob, 7);
        Assert.Equal(CatchUpNotice.None, tracker.OnLevelChanged(Bob, 8));
        Assert.Equal(CatchUpNotice.CaughtUp, tracker.OnLevelChanged(Bob, 9));
        Assert.False(tracker.IsReceiving(Bob));
        Assert.Equal(CatchUpNotice.None, tracker.OnLevelChanged(Bob, 10));
    }

    [Fact]
    public void Quest_xp_is_skipped_and_combat_xp_is_granted_when_behind()
    {
        var tracker = new CatchUpTracker(NewDir());
        tracker.OnLogin(Ada, 12);
        tracker.OnLogin(Bob, 8);
        Assert.False(tracker.ShouldGrant(Bob, 8, withheld: false, questSource: true, amount: 200));
        Assert.True(tracker.ShouldGrant(Bob, 8, withheld: false, questSource: false, amount: 200));
        Assert.False(tracker.ShouldGrant(Ada, 12, withheld: false, questSource: false, amount: 200));
    }

    [Fact]
    public void Levels_survive_a_new_tracker_on_the_same_folder()
    {
        var dir = NewDir();
        var first = new CatchUpTracker(dir);
        first.OnLogin(Ada, 15);
        first.OnLogin(Bob, 10);
        Assert.True(File.Exists(CatchUpRecord.PathFor(dir)));

        var second = new CatchUpTracker(dir);
        Assert.Equal(15, second.HighestLevel);
        Assert.Equal(15, second.SeenLevel(Ada));
        Assert.Equal(10, second.SeenLevel(Bob));
        Assert.Equal(CatchUpNotice.Receiving, second.OnLogin(Bob, 10));
        Assert.Null(second.SeenLevel(Cara));
    }

    [Fact]
    public void Highest_starts_at_six_until_a_higher_player_is_seen()
    {
        var dir = NewDir();
        var tracker = new CatchUpTracker(dir);
        Assert.Equal(6, tracker.HighestLevel);
        Assert.Equal(CatchUpNotice.None, tracker.OnLogin(Ada, 6));
        Assert.True(CatchUpMath.IsHighestRecorded(6, tracker.HighestLevel));
        Assert.Equal(CatchUpNotice.None, tracker.OnLogin(Bob, 5));
        Assert.False(tracker.ShouldGrant(Bob, 5, withheld: false, questSource: false, amount: 40));
        Assert.Equal(CatchUpNotice.Receiving, tracker.OnLogin(Cara, 4));
        Assert.True(tracker.ShouldGrant(Cara, 4, withheld: false, questSource: false, amount: 40));
        Assert.Equal(6, tracker.HighestLevel);

        tracker.OnLogin(Ada, 7);
        Assert.Equal(7, tracker.HighestLevel);
        tracker.OnLogin(Bob, 4);
        Assert.Equal(7, tracker.HighestLevel);

        var reloaded = new CatchUpTracker(dir);
        Assert.Equal(7, reloaded.HighestLevel);
    }

    [Fact]
    public void Saved_file_with_no_higher_level_still_starts_at_six()
    {
        var dir = NewDir();
        File.WriteAllText(CatchUpRecord.PathFor(dir), """
            { "highestLevel": 3, "players": [ { "characterId": "", "steamId": 1, "name": "Ada", "level": 3 } ] }
            """);
        var tracker = new CatchUpTracker(dir);
        Assert.Equal(6, tracker.HighestLevel);
        Assert.Equal(3, tracker.SeenLevel(Ada));
        Assert.True(CatchUpMath.IsBehind(3, tracker.HighestLevel));
        Assert.False(CatchUpMath.IsHighestRecorded(3, tracker.HighestLevel));
    }

    [Fact]
    public void Leave_clears_the_session_flag_but_keeps_the_level()
    {
        var dir = NewDir();
        var tracker = new CatchUpTracker(dir);
        tracker.OnLogin(Ada, 11);
        tracker.OnLogin(Bob, 8);
        tracker.OnLeft(Bob);
        Assert.False(tracker.IsReceiving(Bob));
        Assert.Equal(8, tracker.SeenLevel(Bob));

        var reloaded = new CatchUpTracker(dir);
        Assert.Equal(11, reloaded.HighestLevel);
        Assert.Equal(CatchUpNotice.Receiving, reloaded.OnLogin(Bob, 8));
    }

    private static string NewDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "solo-penalty-catchup", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
