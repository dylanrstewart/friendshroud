namespace SoloPenalty;

public enum PenaltyTransition
{
    None,
    EnterPenalty,
    LeavePenalty,
    LeavePenaltySilent,
}

/// <summary>Pure solo/group/empty state machine. No Kiln types.</summary>
public sealed class SoloStateMachine
{
    public bool Penalized { get; private set; }

    public void Reset() => Penalized = false;

    public void MarkPenalized() => Penalized = true;

    /// <summary>
    /// Compare the wanted state with <see cref="Penalized"/> and act only when they differ.
    /// Solo is <c>1 &lt;= count &lt; minPlayers</c> while enabled. Empty and group are Normal.
    /// </summary>
    public PenaltyTransition Evaluate(int onlineCount, ConfigSnapshot cfg)
    {
        var wantPenalty = cfg.Enabled && onlineCount >= 1 && onlineCount < cfg.MinPlayers;
        if (wantPenalty == Penalized) return PenaltyTransition.None;
        if (wantPenalty)
        {
            Penalized = true;
            return PenaltyTransition.EnterPenalty;
        }

        Penalized = false;
        return onlineCount == 0 ? PenaltyTransition.LeavePenaltySilent : PenaltyTransition.LeavePenalty;
    }
}
