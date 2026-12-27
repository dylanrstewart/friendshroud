using SoloPenalty;
using Xunit;

namespace SoloPenalty.Tests;

public sealed class SoloStateMachineTests
{
    private static ConfigSnapshot Cfg(int minPlayers = 2, bool enabled = true) => new()
    {
        Enabled = enabled,
        MinPlayers = minPlayers,
    };

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(3)]
    public void Empty_or_group_stays_normal(int count)
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(count, Cfg()));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void One_player_enters_penalty_when_min_is_two()
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.EnterPenalty, machine.Evaluate(1, Cfg()));
        Assert.True(machine.Penalized);
    }

    [Fact]
    public void Second_player_leaves_with_notice()
    {
        var machine = new SoloStateMachine();
        machine.Evaluate(1, Cfg());
        Assert.Equal(PenaltyTransition.LeavePenalty, machine.Evaluate(2, Cfg()));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Last_player_leaving_is_silent()
    {
        var machine = new SoloStateMachine();
        machine.Evaluate(1, Cfg());
        Assert.Equal(PenaltyTransition.LeavePenaltySilent, machine.Evaluate(0, Cfg()));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Does_not_apply_twice()
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.EnterPenalty, machine.Evaluate(1, Cfg()));
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(1, Cfg()));
        Assert.True(machine.Penalized);
    }

    [Fact]
    public void MinPlayers_three_treats_one_and_two_as_solo()
    {
        var machine = new SoloStateMachine();
        var cfg = Cfg(minPlayers: 3);
        Assert.Equal(PenaltyTransition.EnterPenalty, machine.Evaluate(1, cfg));
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(2, cfg));
        Assert.True(machine.Penalized);
        Assert.Equal(PenaltyTransition.LeavePenalty, machine.Evaluate(3, cfg));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Disabled_never_penalizes()
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(1, Cfg(enabled: false)));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Disabled_while_penalized_leaves()
    {
        var machine = new SoloStateMachine();
        machine.Evaluate(1, Cfg());
        Assert.Equal(PenaltyTransition.LeavePenalty, machine.Evaluate(1, Cfg(enabled: false)));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Zero_to_three_does_nothing()
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(0, Cfg()));
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(3, Cfg()));
    }
}
