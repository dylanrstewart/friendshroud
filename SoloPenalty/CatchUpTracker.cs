namespace SoloPenalty;

public enum CatchUpNotice
{
    None,
    Receiving,
    CaughtUp,
}

/// <summary>
/// Tracks recorded levels, login/catch-up notices, and whether an XP gain should be doubled.
/// Session flags are in memory; levels persist in <see cref="CatchUpRecord"/>.
/// </summary>
public sealed class CatchUpTracker
{
    private readonly string _dataDirectory;
    private readonly CatchUpRecord _record;
    private readonly HashSet<string> _receiving = new(StringComparer.Ordinal);

    public CatchUpTracker(string dataDirectory, CatchUpRecord? record = null)
    {
        _dataDirectory = dataDirectory;
        _record = record ?? CatchUpRecord.Load(dataDirectory);
    }

    public CatchUpRecord Record => _record;
    public int HighestLevel => _record.HighestLevel;

    public int? SeenLevel(CatchUpIdentity id) => _record.SeenLevel(id);

    public bool IsReceiving(CatchUpIdentity id) => _receiving.Contains(id.SessionKey);

    /// <summary>Login: persist the seen level, then tell the player if they are behind.</summary>
    public CatchUpNotice OnLogin(CatchUpIdentity id, int level)
    {
        Observe(id, level);
        if (CatchUpMath.IsBehind(level, _record.HighestLevel))
        {
            _receiving.Add(id.SessionKey);
            return CatchUpNotice.Receiving;
        }
        _receiving.Remove(id.SessionKey);
        return CatchUpNotice.None;
    }

    /// <summary>
    /// Level change while online. Updates the record. Sends the catch-up-ended notice only
    /// when this session already told the player they were receiving catch-up XP.
    /// </summary>
    public CatchUpNotice OnLevelChanged(CatchUpIdentity id, int level)
    {
        Observe(id, level);
        if (_receiving.Contains(id.SessionKey) && !CatchUpMath.IsBehind(level, _record.HighestLevel))
        {
            _receiving.Remove(id.SessionKey);
            return CatchUpNotice.CaughtUp;
        }
        return CatchUpNotice.None;
    }

    public void OnLeft(CatchUpIdentity id) => _receiving.Remove(id.SessionKey);

    public bool ShouldGrant(CatchUpIdentity id, int playerLevel, bool withheld, bool questSource, uint amount)
    {
        if (playerLevel > 0) Observe(id, playerLevel);
        var level = playerLevel > 0 ? playerLevel : _record.SeenLevel(id) ?? 0;
        return CatchUpMath.ShouldGrant(withheld, questSource, amount, level, _record.HighestLevel);
    }

    public void Observe(CatchUpIdentity id, int level)
    {
        if (level <= 0) return;
        var beforeHighest = _record.HighestLevel;
        var beforeLevel = _record.SeenLevel(id);
        _record.Observe(id, level);
        if (beforeLevel != level || beforeHighest != _record.HighestLevel)
            _record.Save(_dataDirectory);
    }
}
