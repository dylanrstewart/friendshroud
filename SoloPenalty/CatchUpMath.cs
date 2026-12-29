namespace SoloPenalty;

/// <summary>Catch-up XP rules with no Kiln types. A player more than 1 level behind the recorded highest gets double XP.</summary>
public static class CatchUpMath
{
    public const int AllowedGap = 1;

    public const string ReceivingMessage = "You are receiving catch-up XP.";
    public const string CaughtUpMessage = "You are no longer receiving catch-up XP.";

    /// <summary>True when <paramref name="playerLevel"/> is more than 1 below <paramref name="highestLevel"/>.</summary>
    public static bool IsBehind(int playerLevel, int highestLevel) =>
        playerLevel > 0 && highestLevel > 0 && highestLevel - playerLevel > AllowedGap;

    /// <summary>
    /// True when this player is the highest recorded level. A highest of 0 means nobody has been
    /// recorded yet, so the only online player is treated as the highest. An unknown level is not
    /// treated as the highest once a highest has been recorded.
    /// </summary>
    public static bool IsHighestRecorded(int? playerLevel, int highestLevel)
    {
        if (highestLevel <= 0) return true;
        return playerLevel is > 0 && playerLevel.Value >= highestLevel;
    }

    /// <summary>
    /// Extra grant for one announced XP gain. Quest XP and withheld quest rewards are skipped.
    /// Combat, mining, exploration, lore, item sets, and unlabeled gains are doubled.
    /// </summary>
    public static bool ShouldGrant(bool withheld, bool questSource, uint amount, int playerLevel, int highestLevel) =>
        !withheld && !questSource && amount > 0 && IsBehind(playerLevel, highestLevel);
}
