using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class CatchUpMathTests
{
    [Theory]
    [InlineData(10, 10, false)]
    [InlineData(9, 10, false)]
    [InlineData(8, 10, true)]
    [InlineData(1, 3, true)]
    [InlineData(0, 10, false)]
    [InlineData(5, 0, false)]
    public void Behind_means_more_than_one_level(int player, int highest, bool behind) =>
        Assert.Equal(behind, CatchUpMath.IsBehind(player, highest));

    [Fact]
    public void Quest_xp_is_not_doubled()
    {
        Assert.False(CatchUpMath.ShouldGrant(withheld: false, questSource: true, amount: 100, playerLevel: 5, highestLevel: 10));
    }

    [Fact]
    public void Withheld_gain_is_not_doubled()
    {
        Assert.False(CatchUpMath.ShouldGrant(withheld: true, questSource: false, amount: 100, playerLevel: 5, highestLevel: 10));
    }

    [Fact]
    public void Non_quest_xp_is_doubled_when_behind()
    {
        Assert.True(CatchUpMath.ShouldGrant(false, questSource: false, amount: 50, playerLevel: 5, highestLevel: 10));
    }

    [Fact]
    public void Zero_amount_is_not_granted()
    {
        Assert.False(CatchUpMath.ShouldGrant(false, false, 0, 5, 10));
    }

    [Fact]
    public void Player_within_one_level_is_not_granted()
    {
        Assert.False(CatchUpMath.ShouldGrant(false, false, 50, 9, 10));
    }

    [Theory]
    [InlineData(10, 10, true)]
    [InlineData(9, 10, false)]
    [InlineData(8, 10, false)]
    [InlineData(6, 6, true)]
    [InlineData(5, 6, false)]
    [InlineData(null, 6, false)]
    [InlineData(null, 10, false)]
    public void Highest_recorded_requires_a_known_level_once_someone_has_been_seen(int? player, int highest, bool isHighest) =>
        Assert.Equal(isHighest, CatchUpMath.IsHighestRecorded(player, highest));

    [Fact]
    public void Exactly_one_level_behind_gets_neither_catch_up_nor_solo_highest()
    {
        Assert.False(CatchUpMath.IsBehind(9, 10));
        Assert.False(CatchUpMath.ShouldGrant(false, false, 50, 9, 10));
        Assert.False(CatchUpMath.IsHighestRecorded(9, 10));
        Assert.False(PenaltyMath.IsSolo(1, new ConfigSnapshot(), soloPlayerIsHighest: false));
    }
}
