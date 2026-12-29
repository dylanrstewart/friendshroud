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
    /// Solo penalty applies only with exactly 1 player who is the highest recorded level.
    /// Empty, group, and a solo player below that highest level are Normal.
    /// </summary>
    public PenaltyTransition Evaluate(int onlineCount, ConfigSnapshot cfg, bool soloPlayerIsHighest = true)
    {
        var wantPenalty = PenaltyMath.IsSolo(onlineCount, cfg, soloPlayerIsHighest);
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
