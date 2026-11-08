using Xunit;

namespace ErikwnkCore.Tests;

public class AudioPositionStateTests
{
    [Fact]
    public void ThePosition_IsLimitedToZeroAndTheLength_AndAnEventComesOnlyForARealChange()
    {
        AudioPositionState state = new AudioPositionState { Duration = TimeSpan.FromSeconds(100) };
        int raised = 0;
        state.PositionChanged += (s, e) => raised++;

        state.Position = TimeSpan.FromSeconds(500);
        Assert.Equal(TimeSpan.FromSeconds(100), state.Position);
        state.Position = TimeSpan.FromSeconds(100);
        state.Position = TimeSpan.FromSeconds(-5);

        Assert.Equal(TimeSpan.Zero, state.Position);
        Assert.Equal(2, raised);
    }

    [Fact]
    public void AShorterLength_PullsThePositionBack_AndAnUnknownLengthLimitsNothing()
    {
        AudioPositionState state = new AudioPositionState();
        state.Position = TimeSpan.FromSeconds(50);
        Assert.Equal(TimeSpan.FromSeconds(50), state.Position);

        state.Duration = TimeSpan.FromSeconds(30);
        Assert.Equal(TimeSpan.FromSeconds(30), state.Position);

        state.Duration = TimeSpan.FromSeconds(-1);
        Assert.Equal(TimeSpan.Zero, state.Duration);
    }
}
