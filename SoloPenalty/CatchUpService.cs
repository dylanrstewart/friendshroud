using Kiln;

namespace SoloPenalty;

/// <summary>
/// Live catch-up XP: read levels, persist them, grant a matching extra amount, and send the two notices.
/// Does not change world XP factors.
/// </summary>
public sealed class CatchUpService
{
    private readonly CatchUpTracker _tracker;
    private readonly Action<string> _info;
    private readonly Action<string> _warn;
    private readonly Dictionary<uint, CatchUpIdentity> _pendingLogin = [];
    private readonly HashSet<uint> _loginNoticed = [];
    private bool _unavailableLogged;
    private bool _gainsUnavailableLogged;

    public CatchUpService(string dataDirectory, Action<string> info, Action<string> warn)
    {
        _tracker = new CatchUpTracker(dataDirectory);
        _info = info;
        _warn = warn;
    }

    public CatchUpTracker Tracker => _tracker;

    public bool LevelsAvailable => Progression.Available && Progression.Status is { Levels: true };

    /// <summary>
    /// Whether the only online player is the highest recorded level. Unknown until that player
    /// has a live or persisted level, once a highest has been recorded.
    /// </summary>
    public bool SoloPlayerIsHighest()
    {
        if (!Players.Available || Players.Count != 1) return false;
        var highest = _tracker.HighestLevel;
        if (highest <= 0) return true;
        return CatchUpMath.IsHighestRecorded(TrySoloPlayerLevel(), highest);
    }

    public int? TrySoloPlayerLevel()
    {
        if (!Players.Available || Players.Count != 1) return null;
        Player? solo = null;
        foreach (var player in Players.All)
        {
            solo = player;
            break;
        }
        if (solo is null) return null;

        if (LevelsAvailable)
        {
            var live = ReadLevel(solo);
            if (live is not null)
            {
                _tracker.Observe(IdentityOf(solo), live.Value);
                return live;
            }
        }

        return _tracker.SeenLevel(IdentityOf(solo));
    }

    public void OnJoined(Player player)
    {
        if (player is null) return;
        TryFinishLogin(player);
    }

    public void OnLeft(Player player)
    {
        if (player is null) return;
        _pendingLogin.Remove(player.Entity.Value);
        _loginNoticed.Remove(player.Entity.Value);
        _tracker.OnLeft(IdentityOf(player));
    }

    public void OnLevelChanged(PlayerLevelChangedEvent e)
    {
        var player = e.Player ?? FindPlayer(e.Entity);
        if (player is null) return;
        var id = IdentityOf(player);
        var notice = _tracker.OnLevelChanged(id, e.NewLevel);
        if (notice == CatchUpNotice.CaughtUp)
            Tell(player, CatchUpMath.CaughtUpMessage);
        if (_pendingLogin.ContainsKey(player.Entity.Value))
            TryFinishLogin(player);
    }

    public void OnExperienceGained(PlayerExperienceGainedEvent e)
    {
        if (!LevelsAvailable)
        {
            LogUnavailable();
            return;
        }

        var player = e.Player ?? FindPlayer(e.Entity);
        if (player is null) return;

        var level = ReadLevel(player);
        if (level is null) return;

        var quest = e.Source == ExperienceSource.Quest;
        if (!_tracker.ShouldGrant(IdentityOf(player), level.Value, e.Withheld, quest, e.Amount))
            return;

        Grant(player.Entity, e.Amount, e.Source);
    }

    public void Tick()
    {
        if (_pendingLogin.Count == 0) return;
        if (!Players.Available) return;
        foreach (var player in Players.All)
        {
            if (_pendingLogin.ContainsKey(player.Entity.Value))
                TryFinishLogin(player);
        }
    }

    public void ObserveOnlinePlayers()
    {
        if (!LevelsAvailable || !Players.Available) return;
        foreach (var player in Players.All)
        {
            var level = ReadLevel(player);
            if (level is null) continue;
            _tracker.Observe(IdentityOf(player), level.Value);
            if (_pendingLogin.ContainsKey(player.Entity.Value) || !_loginNoticed.Contains(player.Entity.Value))
                TryFinishLogin(player);
        }
    }

    private void TryFinishLogin(Player player)
    {
        if (!LevelsAvailable)
        {
            LogUnavailable();
            _pendingLogin[player.Entity.Value] = IdentityOf(player);
            return;
        }

        var level = ReadLevel(player);
        if (level is null)
        {
            _pendingLogin[player.Entity.Value] = IdentityOf(player);
            return;
        }

        _pendingLogin.Remove(player.Entity.Value);
        if (!_loginNoticed.Add(player.Entity.Value))
        {
            _tracker.Observe(IdentityOf(player), level.Value);
            return;
        }
        var notice = _tracker.OnLogin(IdentityOf(player), level.Value);
        if (notice == CatchUpNotice.Receiving)
            Tell(player, CatchUpMath.ReceivingMessage);
    }

    private int? ReadLevel(Player player)
    {
        try
        {
            var snap = Progression.Get(player.Entity) ?? player.Progression.Read();
            if (snap is null || !snap.HasLevel || snap.Level <= 0) return null;
            return snap.Level;
        }
        catch (Exception ex)
        {
            _warn($"solo-penalty: could not read level for {player.Name} ({ex.Message})");
            return null;
        }
    }

    private void Grant(EntityId entity, uint amount, ExperienceSource source)
    {
        if (Progression.Status is { ExperienceGains: false })
            LogGainsUnavailable();

        try
        {
            var task = Progression.AddExperience(entity, amount, source, sendEvent: false);
            _ = FinishGrant(task, entity, amount);
        }
        catch (Exception ex)
        {
            _warn($"solo-penalty: catch-up XP grant failed ({ex.Message})");
        }
    }

    private async Task FinishGrant(Task<ProgressionResult> task, EntityId entity, uint amount)
    {
        try
        {
            var result = await task.ConfigureAwait(false);
            if (!result.Ok)
                _warn($"solo-penalty: catch-up XP grant of {amount} for entity {entity.Value} failed ({result.Reason})");
        }
        catch (Exception ex)
        {
            _warn($"solo-penalty: catch-up XP grant of {amount} for entity {entity.Value} failed ({ex.Message})");
        }
    }

    private void Tell(Player player, string text)
    {
        _info($"solo-penalty: {player.Name}: {text}");
        if (!Chat.Available)
        {
            _warn("solo-penalty: chat is unavailable; the catch-up notice was logged only");
            return;
        }
        if (!Chat.Tell(player.Entity, text))
            _warn($"solo-penalty: could not tell {player.Name} the catch-up notice");
    }

    private void LogUnavailable()
    {
        if (_unavailableLogged) return;
        _unavailableLogged = true;
        _warn("solo-penalty: kiln.progression levels are unavailable; catch-up XP is off");
    }

    private void LogGainsUnavailable()
    {
        if (_gainsUnavailableLogged) return;
        _gainsUnavailableLogged = true;
        _warn("solo-penalty: players.xp_gained is unavailable; catch-up XP grants cannot see gains");
    }

    public static CatchUpIdentity IdentityOf(Player player) =>
        new(player.CharacterId, player.SteamId, player.Name ?? "");

    private static Player? FindPlayer(EntityId entity)
    {
        if (!Players.Available) return null;
        try { return Players.Find(entity); }
        catch (KilnUnavailableException) { return null; }
    }
}
