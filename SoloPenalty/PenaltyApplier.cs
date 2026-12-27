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

    public bool TryEnter(ConfigSnapshot cfg)
    {
        if (!_settings.Available)
        {
            Penalized = true;
            PendingRestore = false;
            return true;
        }
        if (!_settings.Ready) return false;

        var managed = PenaltyMath.ManagedSettings(cfg);
        var pending = new List<(string Name, double Next, bool Last)>();
        foreach (var (name, multiplier) in managed)
        {
            if (!_settings.Has(name))
            {
                WarnMissing(name);
                continue;
            }
            pending.Add((name, 0, false));
        }

        _applied.Clear();
        for (var i = 0; i < pending.Count; i++)
        {
            var name = pending[i].Name;
            var multiplier = managed.First(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Multiplier;
            double baseline;
            try
            {
                if (!SettingValues.TryDouble(_settings.Get(name), out baseline))
                {
                    _warn($"solo-penalty: {name} is not a numeric factor on this game build; skipped");
                    continue;
                }
            }
            catch (Exception ex)
            {
                _warn($"solo-penalty: could not read {name} ({ex.Message}); skipped");
                continue;
            }

            var next = PenaltyMath.Apply(baseline, multiplier);
            var last = i == pending.Count - 1;
            if (!_settings.TrySet(name, next, out var before, out var after, out var error, resend: last, anyValue: false))
            {
                _warn($"solo-penalty: could not set {name} to {next} ({error})");
                continue;
            }

            var recordedBefore = SettingValues.TryDouble(before, out var b) ? b : baseline;
            var recordedAfter = SettingValues.TryDouble(after, out var a) ? a : next;
            _applied[name] = new AppliedSetting(recordedBefore, recordedAfter);
            _info($"solo-penalty: {name} {recordedBefore} -> {recordedAfter} (x{multiplier})");
        }

        WriteJournal();
        Penalized = true;
        PendingRestore = false;
        return true;
    }

    public bool TryLeave()
    {
        if (!_settings.Available)
        {
            ClearPenalty();
            return true;
        }
        if (!_settings.Ready)
        {
            PendingRestore = true;
            return false;
        }

        var names = _applied.Keys.ToList();
        for (var i = 0; i < names.Count; i++)
        {
            var name = names[i];
            var record = _applied[name];
            if (!_settings.Has(name))
            {
                WarnMissing(name);
                continue;
            }

            object current;
            try { current = _settings.Get(name); }
            catch (Exception ex)
            {
                _warn($"solo-penalty: could not read {name} while restoring ({ex.Message})");
                PendingRestore = true;
                return false;
            }

            if (!SettingValues.Same(current, record.After))
            {
                _info($"solo-penalty: {name} was changed by someone else ({current}, this mod set {record.After}); left as it is");
                continue;
            }

            var last = i == names.Count - 1;
            if (!_settings.TrySet(name, record.Before, out _, out _, out var error, resend: last, anyValue: true))
            {
                _warn($"solo-penalty: {name} could not be put back to {record.Before} ({error})");
                PendingRestore = true;
                return false;
            }
            _info($"solo-penalty: {name} restored to {record.Before}");
        }

        ClearPenalty();
        return true;
    }

    public void MarkPenalizedWithoutSettings()
    {
        Penalized = true;
        PendingRestore = false;
    }

    private void ClearPenalty()
    {
        _applied.Clear();
        Penalized = false;
        PendingRestore = false;
        CrashJournal.Delete(_dataDirectory);
    }

    private void WriteJournal()
    {
        var journal = new CrashJournal { Penalized = true };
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
