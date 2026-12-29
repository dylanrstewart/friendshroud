namespace SoloPenalty;

/// <summary>
/// Applies and restores live world settings. Restore puts a setting back only if it still holds
/// the value this mod set (CalmBell pattern). Never writes settings to disk.
/// </summary>
public sealed class PenaltyApplier
{
    private readonly IWorldSettings _settings;
    private readonly string _dataDirectory;
    private readonly Action<string> _info;
    private readonly Action<string> _warn;
    private readonly HashSet<string> _missingWarned = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AppliedSetting> _applied = new(StringComparer.OrdinalIgnoreCase);

    public PenaltyApplier(IWorldSettings settings, string dataDirectory, Action<string> info, Action<string> warn)
    {
        _settings = settings;
        _dataDirectory = dataDirectory;
        _info = info;
        _warn = warn;
    }

    public bool Penalized { get; private set; }
    public bool PendingRestore { get; private set; }
    public bool HasOverrides => _applied.Count > 0;
    public IReadOnlyDictionary<string, AppliedSetting> Applied => _applied;

    public bool CanChangeSettings => _settings.Available && _settings.Ready;

    /// <summary>On load: if a crash journal exists, restore values that are still ours, then delete it.</summary>
    public bool TryRecoverJournal()
    {
        var journal = CrashJournal.TryRead(_dataDirectory);
        if (journal is null) return true;
        if (!_settings.Available)
        {
            _warn("solo-penalty: crash journal found but kiln.settings is unavailable; leaving live values as they are");
            CrashJournal.Delete(_dataDirectory);
            return true;
        }
        if (!_settings.Ready) return false;

        foreach (var (name, applied) in journal.Applied)
        {
            if (!_settings.Has(name))
            {
                WarnMissing(name);
                continue;
            }
            if (!journal.Baseline.TryGetValue(name, out var baseline)) continue;
            object current;
            try { current = _settings.Get(name); }
            catch (Exception ex)
            {
                _warn($"solo-penalty: could not read {name} during journal recovery ({ex.Message})");
                continue;
            }
            if (!SettingValues.Same(current, applied))
            {
                _info($"solo-penalty: {name} is {current} after restart, not the journal value {applied}; left as it is");
                continue;
            }
            if (!_settings.TrySet(name, baseline, out _, out _, out var error, resend: true, anyValue: true))
            {
                _warn($"solo-penalty: could not restore {name} from the crash journal ({error})");
                return false;
            }
            _info($"solo-penalty: restored {name} from the crash journal ({applied} -> {baseline})");
        }

        CrashJournal.Delete(_dataDirectory);
        Penalized = false;
        PendingRestore = false;
        _applied.Clear();
        return true;
    }

    public bool TryEnter(ConfigSnapshot cfg) => TrySync(1, cfg);

    public bool TryLeave() => TrySync(0, new ConfigSnapshot { Enabled = false, GroupBossDamageEnabled = false });

    /// <summary>
    /// Bring every managed setting to the value required by <paramref name="playerCount"/>.
    /// Multipliers always use the captured baseline, never an already-scaled live value.
    /// </summary>
    public bool TrySync(int playerCount, ConfigSnapshot cfg, bool soloPlayerIsHighest = true)
    {
        if (!_settings.Available)
        {
            Penalized = PenaltyMath.IsSolo(playerCount, cfg, soloPlayerIsHighest);
            PendingRestore = false;
            if (playerCount <= 0) _applied.Clear();
            return true;
        }
        if (!_settings.Ready)
        {
            if (playerCount <= 0 || !cfg.Enabled) PendingRestore = HasOverrides;
            return false;
        }

        var targets = PenaltyMath.TargetMultipliers(playerCount, cfg, soloPlayerIsHighest)
            .Where(t => !t.Name.Equals(PenaltyMath.ShroudTimeSetting, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var work = new List<(string Name, double Multiplier)>();
        foreach (var target in targets)
        {
            if (!_settings.Has(target.Name))
            {
                WarnMissing(target.Name);
                continue;
            }
            work.Add(target);
        }

        if (_settings.Has(PenaltyMath.ShroudTimeSetting))
        {
            if (!TryApplyShroud(playerCount, cfg, soloPlayerIsHighest, last: false, dryRun: true, out _))
            {
                PendingRestore = true;
                return false;
            }
            // Always run the real pass: a dry run that finds someone else changed the factor
            // still has to drop our journal record, even when no write is needed.
            work.Add((PenaltyMath.ShroudTimeSetting, 0));
        }
        else if (PenaltyMath.IsSolo(playerCount, cfg, soloPlayerIsHighest) && cfg.ShroudTimerEnabled)
        {
            WarnMissing(PenaltyMath.ShroudTimeSetting);
        }

        var writes = new List<(string Name, double Multiplier)>();
        foreach (var item in work)
        {
            if (item.Name.Equals(PenaltyMath.ShroudTimeSetting, StringComparison.OrdinalIgnoreCase) || NeedsWrite(item.Name, item.Multiplier))
                writes.Add(item);
            else if (!TryApplyOne(item.Name, item.Multiplier, last: false))
            {
                PendingRestore = true;
                return false;
            }
        }

        for (var i = 0; i < writes.Count; i++)
        {
            var (name, multiplier) = writes[i];
            var last = i == writes.Count - 1;
            var ok = name.Equals(PenaltyMath.ShroudTimeSetting, StringComparison.OrdinalIgnoreCase)
                ? TryApplyShroud(playerCount, cfg, soloPlayerIsHighest, last, dryRun: false, out _)
                : TryApplyOne(name, multiplier, last);
            if (!ok)
            {
                PendingRestore = true;
                return false;
            }
        }

        Penalized = PenaltyMath.IsSolo(playerCount, cfg, soloPlayerIsHighest);
        PendingRestore = false;
        if (_applied.Count == 0) CrashJournal.Delete(_dataDirectory);
        else WriteJournal(playerCount, cfg);
        return true;
    }

    public void MarkPenalizedWithoutSettings()
    {
        Penalized = true;
        PendingRestore = false;
    }

    private bool TryApplyShroud(int playerCount, ConfigSnapshot cfg, bool soloPlayerIsHighest, bool last, bool dryRun, out bool needsWrite)
    {
        needsWrite = false;
        var name = PenaltyMath.ShroudTimeSetting;
        object currentObj;
        try { currentObj = _settings.Get(name); }
        catch (Exception ex)
        {
            _warn($"solo-penalty: could not read {name} ({ex.Message})");
            return false;
        }
        if (!SettingValues.TryDouble(currentObj, out var current))
        {
            _warn($"solo-penalty: {name} is not a numeric factor on this game build; skipped");
            return true;
        }

        var ours = _applied.TryGetValue(name, out var record) && SettingValues.Same(current, record.After);
        if (_applied.ContainsKey(name) && !ours)
        {
            if (!dryRun)
            {
                _info($"solo-penalty: {name} was changed by someone else ({current}, this mod set {record.After}); left as it is");
                _applied.Remove(name);
            }
            return true;
        }

        var baseline = ours ? record.Before : current;
        var next = PenaltyMath.ShroudTimeFactorTarget(playerCount, cfg, baseline, soloPlayerIsHighest: soloPlayerIsHighest);
        needsWrite = !SettingValues.Same(current, next);
        if (dryRun) return true;
        if (!needsWrite)
        {
            if (SettingValues.Same(next, baseline)) _applied.Remove(name);
            else _applied[name] = new AppliedSetting(baseline, current);
            return true;
        }

        var restoring = SettingValues.Same(next, baseline);
        if (!_settings.TrySet(name, next, out _, out var after, out var error, resend: last, anyValue: restoring))
        {
            _warn($"solo-penalty: could not set {name} to {next} ({error})");
            return false;
        }

        var recordedAfter = SettingValues.TryDouble(after, out var a) ? a : next;
        if (SettingValues.Same(recordedAfter, baseline))
        {
            _applied.Remove(name);
            _info($"solo-penalty: {name} restored to {baseline}");
        }
        else
        {
            _applied[name] = new AppliedSetting(baseline, recordedAfter);
            _info($"solo-penalty: {name} {baseline} -> {recordedAfter} ({cfg.ShroudTimerMaxMinutes:0.###} min cap factor)");
        }
        return true;
    }

    private bool NeedsWrite(string name, double multiplier)
    {
        try
        {
            if (!SettingValues.TryDouble(_settings.Get(name), out var current)) return false;
            var ours = _applied.TryGetValue(name, out var record) && SettingValues.Same(current, record.After);
            if (_applied.ContainsKey(name) && !ours) return false;
            var baseline = ours ? record.Before : current;
            return !SettingValues.Same(current, PenaltyMath.Apply(baseline, multiplier));
        }
        catch
        {
            return true;
        }
    }

    private bool TryApplyOne(string name, double multiplier, bool last)
    {
        object currentObj;
        try { currentObj = _settings.Get(name); }
        catch (Exception ex)
        {
            _warn($"solo-penalty: could not read {name} ({ex.Message})");
            return false;
        }
        if (!SettingValues.TryDouble(currentObj, out var current))
        {
            _warn($"solo-penalty: {name} is not a numeric factor on this game build; skipped");
            return true;
        }

        var ours = _applied.TryGetValue(name, out var record) && SettingValues.Same(current, record.After);
        if (_applied.ContainsKey(name) && !ours)
        {
            _info($"solo-penalty: {name} was changed by someone else ({current}, this mod set {record.After}); left as it is");
            _applied.Remove(name);
            return true;
        }

        var baseline = ours ? record.Before : current;
        var next = PenaltyMath.Apply(baseline, multiplier);

        if (SettingValues.Same(current, next))
        {
            if (SettingValues.Same(next, baseline))
                _applied.Remove(name);
            else
                _applied[name] = new AppliedSetting(baseline, current);
            return true;
        }

        var restoring = SettingValues.Same(next, baseline);
        if (!_settings.TrySet(name, next, out var before, out var after, out var error, resend: last, anyValue: restoring))
        {
            _warn($"solo-penalty: could not set {name} to {next} ({error})");
            return false;
        }

        var recordedAfter = SettingValues.TryDouble(after, out var a) ? a : next;
        if (SettingValues.Same(recordedAfter, baseline))
        {
            _applied.Remove(name);
            _info($"solo-penalty: {name} restored to {baseline}");
        }
        else
        {
            _applied[name] = new AppliedSetting(baseline, recordedAfter);
            _info($"solo-penalty: {name} {baseline} -> {recordedAfter} (x{multiplier})");
        }
        return true;
    }

    private void WriteJournal(int playerCount, ConfigSnapshot cfg)
    {
        var journal = new CrashJournal
        {
            Penalized = Penalized,
            GroupScaled = playerCount >= 2 && cfg.Enabled && cfg.GroupBossDamageEnabled,
            PlayerCount = playerCount,
        };
        foreach (var (name, record) in _applied)
        {
            journal.Baseline[name] = record.Before;
            journal.Applied[name] = record.After;
        }
        try { journal.Write(_dataDirectory); }
        catch (Exception ex) { _warn($"solo-penalty: could not write the crash journal ({ex.Message})"); }
    }

    private void WarnMissing(string name)
    {
        if (_missingWarned.Add(name))
            _warn($"solo-penalty: setting {name} is not on this game build; skipped");
    }
}

public readonly record struct AppliedSetting(double Before, double After);
