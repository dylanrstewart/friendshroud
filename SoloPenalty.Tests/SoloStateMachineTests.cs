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
    public void Two_players_are_not_solo_even_when_min_players_is_three()
    {
        var machine = new SoloStateMachine();
        var cfg = Cfg(minPlayers: 3);
        Assert.Equal(PenaltyTransition.EnterPenalty, machine.Evaluate(1, cfg));
        Assert.Equal(PenaltyTransition.LeavePenalty, machine.Evaluate(2, cfg));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Solo_player_below_the_highest_recorded_level_is_not_penalized()
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.None, machine.Evaluate(1, Cfg(), soloPlayerIsHighest: false));
        Assert.False(machine.Penalized);
    }

    [Fact]
    public void Solo_player_who_is_the_highest_is_penalized()
    {
        var machine = new SoloStateMachine();
        Assert.Equal(PenaltyTransition.EnterPenalty, machine.Evaluate(1, Cfg(), soloPlayerIsHighest: true));
        Assert.True(machine.Penalized);
    }

    [Fact]
    public void Catching_up_to_the_highest_turns_the_solo_penalty_on()
    {
        var machine = new SoloStateMachine();
        machine.Evaluate(1, Cfg(), soloPlayerIsHighest: false);
        Assert.Equal(PenaltyTransition.EnterPenalty, machine.Evaluate(1, Cfg(), soloPlayerIsHighest: true));
        Assert.True(machine.Penalized);
    }

    [Fact]
    public void Falling_below_the_highest_restores_normal_rates()
    {
        var machine = new SoloStateMachine();
        machine.Evaluate(1, Cfg(), soloPlayerIsHighest: true);
        Assert.Equal(PenaltyTransition.LeavePenalty, machine.Evaluate(1, Cfg(), soloPlayerIsHighest: false));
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
