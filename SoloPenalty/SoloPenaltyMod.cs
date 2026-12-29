using Kiln;

namespace SoloPenalty;

/// <summary>Entry point: Kiln creates one instance per load and calls OnLoad on the server's tick thread.</summary>
public sealed class SoloPenaltyMod : Mod
{
    private static readonly TimeSpan SafetyPoll = TimeSpan.FromSeconds(5);

    private ModConfig<SoloPenaltyConfig>? _cfg;
    private ConfigFile? _cfgFile;
    private readonly SoloStateMachine _machine = new();
    private PenaltyApplier? _applier;
    private CatchUpService? _catchUp;
    private IWorldSettings _settings = new KilnWorldSettings();
    private bool _worldLive;
    private bool _journalRecovered;
    private bool _settingsUnavailableLogged;
    private bool _playersUnavailableLogged;
    private int _lastEvaluatedCount = -1;
    private bool? _lastSoloIsHighest;
    private double _pollMs;
    private double _graceMs;
    private bool _graceArmed;
    private bool _configDirty;

    public override void OnLoad()
    {
        Log.Info($"{Context.Info.Name} {Context.Info.Version} loaded (Kiln {Game.KilnVersion}, phase {Lifecycle.Phase})");

        _cfg = Config.Register<SoloPenaltyConfig>();
        _cfg.Changed += OnConfigChanged;
        _cfgFile = _cfg;

        _applier = new PenaltyApplier(_settings, Context.DataDirectory, Log.Info, Log.Warn);
        _catchUp = new CatchUpService(Context.DataDirectory, Log.Info, Log.Warn);

        if (Players.Available)
        {
            Players.Joined += OnPlayerJoined;
            Players.JoinedOrPresent += OnPlayerJoinedOrPresent;
            Players.Left += OnPlayerLeft;
        }
        Context.Tick.Pre += OnPre;

        if (Lifecycle.IsServerRunning) _worldLive = true;
        TryEvaluate("load");
    }

    public override void OnUnload()
    {
        if (Players.Available)
        {
            Players.Joined -= OnPlayerJoined;
            Players.JoinedOrPresent -= OnPlayerJoinedOrPresent;
            Players.Left -= OnPlayerLeft;
        }
        if (_cfg is not null) _cfg.Changed -= OnConfigChanged;

        if (_applier is { HasOverrides: true } || _applier is { Penalized: true } || _machine.Penalized)
        {
            if (_applier is not null && !_applier.TryLeave())
                Log.Warn("solo-penalty: unloading while the baseline could not be put back (settings not ready); the crash journal stays");
            else
                Log.Info("solo-penalty: restored baseline on unload");
        }
        else
        {
            Log.Info("solo-penalty: unloading");
        }
    }

    [Subscribe]
    private void OnServerStarted(ServerStartedEvent e)
    {
        _worldLive = true;
        Log.Info($"solo-penalty: the world is live (step {e.Step})");
        TryEvaluate("server-started");
    }

    private void OnPlayerJoined(Player player) => TryEvaluate("joined");

    private void OnPlayerJoinedOrPresent(Player player) => _catchUp?.OnJoined(player);

    private void OnPlayerLeft(Player player)
    {
        _catchUp?.OnLeft(player);
        TryEvaluate("left");
    }

    [Subscribe]
    private void OnExperienceGained(PlayerExperienceGainedEvent e) => _catchUp?.OnExperienceGained(e);

    [Subscribe]
    private void OnLevelChanged(PlayerLevelChangedEvent e)
    {
        _catchUp?.OnLevelChanged(e);
        TryEvaluate("level");
    }

    private void OnConfigChanged(ConfigChangedEvent e)
    {
        _configDirty = true;
        TryEvaluate("config");
    }

    private void OnPre(in TickInfo tick)
    {
        if (Lifecycle.IsServerRunning) _worldLive = true;

        _pollMs += tick.WallDeltaMs;
        var pollDue = _pollMs >= SafetyPoll.TotalMilliseconds;
        if (pollDue) _pollMs = 0;

        if (_graceArmed)
        {
            _graceMs += tick.WallDeltaMs;
            var graceSeconds = Snapshot().GraceSeconds;
            if (_graceMs >= graceSeconds * 1000.0)
            {
                _graceArmed = false;
                _catchUp?.Tick();
                TryEvaluate("grace");
                return;
            }
        }

        _catchUp?.Tick();
        if (pollDue) _catchUp?.ObserveOnlinePlayers();

        var soloOnline = Players.Available && Players.Count == 1;
        if (!_journalRecovered || (_applier?.PendingRestore ?? false) || !_worldLive || NeedsReadyWait() || pollDue || soloOnline)
            TryEvaluate(pollDue ? "poll" : "tick");
    }

    private void TryEvaluate(string reason)
    {
        if (_cfg is null || _applier is null) return;
        if (!_worldLive && !Lifecycle.IsServerRunning) return;
        _worldLive = true;

        if (!_settings.Available)
        {
            if (!_settingsUnavailableLogged)
            {
                Log.Warn("solo-penalty: kiln.settings is unavailable; penalties are disabled, chat and status stay on");
                _settingsUnavailableLogged = true;
            }
        }
        else if (!_settings.Ready)
        {
            return;
        }

        if (!_journalRecovered)
        {
            if (!_applier.TryRecoverJournal()) return;
            _journalRecovered = true;
        }

        if (_applier.PendingRestore)
        {
            if (!_applier.TrySync(Players.Available ? Players.Count : 0, Snapshot(), SoloPlayerIsHighest())) return;
            if (!_applier.HasOverrides) _machine.Reset();
        }

        if (!Players.Available)
        {
            if (!_playersUnavailableLogged)
            {
                Log.Warn("solo-penalty: kiln.players is unavailable; cannot read the online count");
                _playersUnavailableLogged = true;
            }
            return;
        }

        var cfg = Snapshot();
        var count = Players.Count;

        if (_configDirty)
            _configDirty = false;

        var soloIsHighest = SoloPlayerIsHighest();
        if (reason == "poll" && count == _lastEvaluatedCount && soloIsHighest == _lastSoloIsHighest && !_graceArmed && !_configDirty) return;

        var wantPenalty = PenaltyMath.IsSolo(count, cfg, soloIsHighest);
        if (wantPenalty && !_machine.Penalized && cfg.GraceSeconds > 0 && reason != "grace")
        {
            if (!_graceArmed)
            {
                _graceArmed = true;
                _graceMs = 0;
                Log.Info($"solo-penalty: {count} player(s) online; waiting {cfg.GraceSeconds}s before the solo penalty");
            }
            // Hold the solo penalty, and drop any group boss-damage scale: at 1 player the two must not stack.
            var hold = new ConfigSnapshot
            {
                Enabled = cfg.Enabled,
                MinPlayers = cfg.MinPlayers,
                GroupBossDamageEnabled = false,
                CombatEnabled = false,
                LootEnabled = false,
                XpEnabled = false,
                IncludeBosses = false,
                ShroudTimerEnabled = cfg.ShroudTimerEnabled,
                ShroudTimerMaxMinutes = cfg.ShroudTimerMaxMinutes,
            };
            if (!_applier.TrySync(count, hold, soloIsHighest)) return;
            _lastEvaluatedCount = count;
            _lastSoloIsHighest = soloIsHighest;
            return;
        }
        if (!wantPenalty)
        {
            _graceArmed = false;
            _graceMs = 0;
        }

        var transition = _machine.Evaluate(count, cfg, soloIsHighest);
        _lastEvaluatedCount = count;
        _lastSoloIsHighest = soloIsHighest;

        if (!_applier.TrySync(count, cfg, soloIsHighest))
        {
            if (transition == PenaltyTransition.EnterPenalty) _machine.Reset();
            else if (transition is PenaltyTransition.LeavePenalty or PenaltyTransition.LeavePenaltySilent)
                _machine.MarkPenalized();
            return;
        }

        switch (transition)
        {
            case PenaltyTransition.EnterPenalty:
                Announce(cfg.Format(cfg.SoloMessage, count), cfg, broadcast: true);
                break;
            case PenaltyTransition.LeavePenalty:
                Announce(cfg.Format(cfg.RestoredMessage, count), cfg, broadcast: true);
                break;
            case PenaltyTransition.LeavePenaltySilent:
                Announce(cfg.Format(cfg.RestoredMessage, count), cfg, broadcast: false);
                break;
        }
    }

    private bool NeedsReadyWait() => _settings.Available && !_settings.Ready;

    private bool SoloPlayerIsHighest() => _catchUp?.SoloPlayerIsHighest() ?? true;

    private ConfigSnapshot Snapshot() => ConfigSnapshot.From(_cfg!.Value);

    private void Announce(string text, ConfigSnapshot cfg, bool broadcast)
    {
        Log.Info($"solo-penalty: {text}");
        if (broadcast && cfg.ChatEnabled && Chat.Available)
            Chat.Broadcast(text);
        else if (broadcast && cfg.ChatEnabled && !Chat.Available)
            Log.Warn("solo-penalty: chat is unavailable; the notice was logged only");
    }

    [Command("solopenalty", Description = "reports solo-penalty state, player count and current setting values", Permission = CommandPermission.Admin)]
    private void SoloPenaltyCommand(CommandContext c)
    {
        var cfg = _cfg is null ? new ConfigSnapshot() : Snapshot();
        var count = Players.Available ? Players.Count : -1;
        var group = count >= 2 ? PenaltyMath.BossDamageMultiplier(count, cfg) : 1.0;
        var highest = _catchUp?.Tracker.HighestLevel ?? 0;
        c.Reply($"solo-penalty: enabled={cfg.Enabled} penalized={_machine.Penalized} players={count} minPlayers={cfg.MinPlayers} bossDamageScale={group:0.###} catchUpHighest={highest}");
        if (!_settings.Available)
        {
            c.Reply("kiln.settings is unavailable");
            return;
        }
        if (!_settings.Ready)
        {
            c.Reply("settings are not ready");
            return;
        }
        foreach (var (name, _) in PenaltyMath.ManagedSettings(cfg))
        {
            if (!_settings.Has(name))
            {
                c.Reply($"  {name}: missing on this game build");
                continue;
            }
            c.Reply($"  {name}: {_settings.Get(name)}");
        }
    }
}
