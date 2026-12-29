using Kiln;
using Kiln.TestKit;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class HarnessTests
{
    [Fact]
    public void Solo_and_group_chat_notices_follow_the_online_count()
    {
        using var kiln = new KilnHarness();
        SeedLevel(kiln, "Ada", 6);
        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        var ada = kiln.Players.Join("Ada");
        kiln.Step();
        Assert.Equal(1, kiln.Run(() => Players.Count));
        Assert.True(HasNotice(kiln, "Solo penalty active"), kiln.DumpLogs());

        var sentAfterSolo = kiln.Chat.Sent.Count;
        var bob = kiln.Players.Join("Bob");
        kiln.Step();
        Assert.Equal(2, kiln.Run(() => Players.Count));
        Assert.True(HasNotice(kiln, "Normal rates restored"), kiln.DumpLogs());

        bob.Leave();
        kiln.Step();
        Assert.Equal(1, kiln.Run(() => Players.Count));
        Assert.True(CountNotice(kiln, "Solo penalty active") >= 2, kiln.DumpLogs());

        var sentBeforeEmpty = kiln.Chat.Sent.Count;
        ada.Leave();
        kiln.Step();
        Assert.Equal(0, kiln.Run(() => Players.Count));
        Assert.Equal(sentBeforeEmpty, kiln.Chat.Sent.Count);
        Assert.True(sentAfterSolo < kiln.Chat.Sent.Count);
    }

    [Fact]
    public void Config_edit_can_disable_the_penalty()
    {
        using var kiln = new KilnHarness();
        SeedLevel(kiln, "Ada", 6);
        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        kiln.Players.Join("Ada");
        kiln.Step();
        Assert.True(HasNotice(kiln, "Solo penalty active"), kiln.DumpLogs());

        var path = Path.Combine(kiln.ConfigDirectory, "solo-penalty.json");
        Assert.True(File.Exists(path), path + "\n" + kiln.DumpLogs());
        var text = File.ReadAllText(path);
        Assert.Contains("\"enabled\": true", text);
        Assert.Contains("\"bossDamageMultiplier\": 2", text);
        Assert.Contains("\"bossHealthMultiplier\": 4", text);
        Assert.Contains("\"maxMinutes\": 1", text);
        File.WriteAllText(path, text.Replace("\"enabled\": true", "\"enabled\": false"));
        kiln.Run(() => Config.Find("solo-penalty")!.Reload());
        kiln.Step();
        Assert.True(HasNotice(kiln, "Normal rates restored"), "config was:\n" + File.ReadAllText(path) + "\n" + kiln.DumpLogs());
    }

    [Fact]
    public void MinPlayers_three_does_not_stack_when_the_second_player_joins()
    {
        using var kiln = new KilnHarness();
        SeedLevel(kiln, "Ada", 6);
        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        var path = Path.Combine(kiln.ConfigDirectory, "solo-penalty.json");
        kiln.Step(); // config file is written on load
        Assert.True(File.Exists(path), kiln.DumpLogs());
        var original = File.ReadAllText(path);
        Assert.Contains("\"minPlayers\": 2", original);
        File.WriteAllText(path, original.Replace("\"minPlayers\": 2", "\"minPlayers\": 3"));
        kiln.Run(() => Config.Find("solo-penalty")!.Reload());
        kiln.Step();

        kiln.Players.Join("Ada");
        kiln.Step();
        var soloAfterAda = CountNotice(kiln, "Solo penalty active");
        Assert.True(soloAfterAda >= 1, kiln.DumpLogs());

        kiln.Players.Join("Bob");
        kiln.Step();
        Assert.Equal(2, kiln.Run(() => Players.Count));
        Assert.Equal(soloAfterAda, CountNotice(kiln, "Solo penalty active"));
        Assert.True(CountNotice(kiln, "Normal rates restored") >= 1, kiln.DumpLogs());
    }

    [Fact]
    public void Existing_config_keeps_old_boss_multipliers()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        var path = Path.Combine(kiln.ConfigDirectory, "solo-penalty.json");
        Assert.True(File.Exists(path), kiln.DumpLogs());
        var text = File.ReadAllText(path)
            .Replace("\"bossDamageMultiplier\": 2", "\"bossDamageMultiplier\": 1.5")
            .Replace("\"bossHealthMultiplier\": 4", "\"bossHealthMultiplier\": 1.5");
        File.WriteAllText(path, text);
        kiln.Run(() => Config.Find("solo-penalty")!.Reload());
        kiln.Step();

        var kept = File.ReadAllText(path);
        Assert.Contains("\"bossDamageMultiplier\": 1.5", kept);
        Assert.Contains("\"bossHealthMultiplier\": 1.5", kept);
    }

    [Fact]
    public void Catch_up_record_survives_mod_load_and_offline_join_sends_no_catch_up_tell()
    {
        using var kiln = new KilnHarness();
        var data = Path.Combine(kiln.DataDirectory, "solo-penalty");
        Directory.CreateDirectory(data);
        var path = CatchUpRecord.PathFor(data);
        File.WriteAllText(path, """
            {
              "highestLevel": 20,
              "players": [
                { "characterId": "", "steamId": 1, "name": "Ada", "level": 20 },
                { "characterId": "", "steamId": 2, "name": "Bob", "level": 10 }
              ]
            }
            """);

        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        var ada = kiln.Players.Join("Ada");
        kiln.Step();
        Assert.DoesNotContain(ada.Chat, line => line.Text.Contains("catch-up XP", StringComparison.OrdinalIgnoreCase));
        Assert.True(File.Exists(path), kiln.DumpLogs());
        var saved = File.ReadAllText(path);
        Assert.Contains("Ada", saved);
        Assert.Contains("Bob", saved);
        Assert.True(kiln.HasLog("kiln.progression", "solo-penalty") || kiln.HasLog("catch-up XP is off", "solo-penalty"), kiln.DumpLogs());
        Assert.True(HasNotice(kiln, "Solo penalty active"), kiln.DumpLogs());
    }

    [Fact]
    public void Solo_player_below_recorded_highest_does_not_get_the_solo_penalty()
    {
        using var kiln = new KilnHarness();
        var data = Path.Combine(kiln.DataDirectory, "solo-penalty");
        Directory.CreateDirectory(data);
        File.WriteAllText(CatchUpRecord.PathFor(data), """
            {
              "highestLevel": 20,
              "players": [
                { "characterId": "", "steamId": 0, "name": "Ada", "level": 10 },
                { "characterId": "", "steamId": 0, "name": "Bob", "level": 20 }
              ]
            }
            """);

        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        kiln.Players.Join("Ada");
        kiln.Step();
        Assert.Equal(1, kiln.Run(() => Players.Count));
        Assert.Equal(0, CountNotice(kiln, "Solo penalty active"));
        Assert.False(HasNotice(kiln, "Solo penalty active"), kiln.DumpLogs());
    }

    [Fact]
    public void Solo_player_exactly_one_level_behind_gets_neither_penalty_nor_catch_up_notice()
    {
        using var kiln = new KilnHarness();
        var data = Path.Combine(kiln.DataDirectory, "solo-penalty");
        Directory.CreateDirectory(data);
        File.WriteAllText(CatchUpRecord.PathFor(data), """
            {
              "highestLevel": 20,
              "players": [
                { "characterId": "", "steamId": 0, "name": "Ada", "level": 19 },
                { "characterId": "", "steamId": 0, "name": "Bob", "level": 20 }
              ]
            }
            """);

        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        var ada = kiln.Players.Join("Ada");
        kiln.Step();
        Assert.Equal(0, CountNotice(kiln, "Solo penalty active"));
        Assert.DoesNotContain(ada.Chat, line => line.Text.Contains("catch-up XP", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Solo_player_at_starting_highest_six_gets_the_solo_penalty()
    {
        using var kiln = new KilnHarness();
        SeedLevel(kiln, "Ada", 6);
        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        kiln.Players.Join("Ada");
        kiln.Step();
        Assert.True(HasNotice(kiln, "Solo penalty active"), kiln.DumpLogs());
    }

    [Fact]
    public void Solo_player_more_than_one_below_starting_six_does_not_get_the_solo_penalty()
    {
        using var kiln = new KilnHarness();
        SeedLevel(kiln, "Ada", 4);
        var mod = kiln.Load<SoloPenalty.SoloPenaltyMod>();
        kiln.Step();
        Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());

        kiln.Players.Join("Ada");
        kiln.Step();
        Assert.Equal(0, CountNotice(kiln, "Solo penalty active"));
        Assert.False(HasNotice(kiln, "Solo penalty active"), kiln.DumpLogs());
    }

    private static void SeedLevel(KilnHarness kiln, string name, int level)
    {
        var data = Path.Combine(kiln.DataDirectory, "solo-penalty");
        Directory.CreateDirectory(data);
        File.WriteAllText(CatchUpRecord.PathFor(data), $$"""
            {
              "highestLevel": 6,
              "players": [
                { "characterId": "", "steamId": 0, "name": "{{name}}", "level": {{level}} }
              ]
            }
            """);
    }

    private static bool HasNotice(KilnHarness kiln, string text) =>
        kiln.Chat.Sent.Any(l => l.Text.Contains(text, StringComparison.Ordinal))
        || kiln.HasLog(text, "solo-penalty");

    private static int CountNotice(KilnHarness kiln, string text) =>
        kiln.Chat.Sent.Count(l => l.Text.Contains(text, StringComparison.Ordinal));
}
