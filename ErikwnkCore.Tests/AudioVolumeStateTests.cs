namespace ErikwnkCore.Audio.Tests;

public sealed class AudioVolumeStateTests
{
    private sealed class OutputProbe : AudioVolumeState
    {
        public readonly List<double> Sent = new List<double>();

        protected override void OnVolumeChanged(EventArgs e)
        {
            Sent.Add(EffectiveVolume);
            base.OnVolumeChanged(e);
        }
    }

    [Fact]
    public void StartsAtFullVolume_NotMuted_AndTakesStartValues()
    {
        AudioVolumeState state = new AudioVolumeState();
        Assert.Equal(1.0, state.Volume);
        Assert.False(state.IsMuted);
        Assert.Equal(1.0, state.EffectiveVolume);

        AudioVolumeState quiet = new AudioVolumeState(0.3, true);
        Assert.Equal(0.3, quiet.Volume);
        Assert.True(quiet.IsMuted);
        Assert.Equal(0.0, quiet.EffectiveVolume);

        Assert.Equal(1.0, new AudioVolumeState(7).Volume);
        Assert.Equal(0.0, new AudioVolumeState(-2).Volume);
        Assert.Equal(1.0, new AudioVolumeState(double.NaN).Volume);
    }

    [Fact]
    public void TheVolumeIsLimitedToZeroUpToOne_AndNotANumberIsIgnored()
    {
        AudioVolumeState state = new AudioVolumeState();

        state.Volume = 5;
        Assert.Equal(1.0, state.Volume);
        state.Volume = -1;
        Assert.Equal(0.0, state.Volume);
        state.Volume = 0.4;
        state.Volume = double.NaN;
        Assert.Equal(0.4, state.Volume);
        state.Volume = double.PositiveInfinity;
        Assert.Equal(1.0, state.Volume);
    }

    [Fact]
    public void TheEventComesOnlyWhenSomethingChanged()
    {
        AudioVolumeState state = new AudioVolumeState(0.5);
        int events = 0;
        state.VolumeChanged += (s, e) => events++;

        state.Volume = 0.5;
        state.IsMuted = false;
        state.Volume = double.NaN;
        Assert.Equal(0, events);

        state.Volume = 0.6;
        state.IsMuted = true;
        Assert.Equal(2, events);

        // A value that is limited to what it is already changes nothing, either.
        state.Volume = 0.6;
        state.Volume = 1.0;
        state.Volume = 7;
        Assert.Equal(3, events);
    }

    [Fact]
    public void TheEventHasTheStateAsSender()
    {
        AudioVolumeState state = new AudioVolumeState();
        object? sender = null;
        state.VolumeChanged += (s, e) => sender = s;

        state.IsMuted = true;

        Assert.Same(state, sender);
    }

    [Fact]
    public void ToGain_RaisesTheVolumeToThePower_AndKeepsTheEnds()
    {
        Assert.Equal(0.25, AudioVolumeState.ToGain(0.5), 10);
        Assert.Equal(0.125, AudioVolumeState.ToGain(0.5, 3), 10);
        Assert.Equal(0.5, AudioVolumeState.ToGain(0.5, 1), 10);
        Assert.Equal(0.0, AudioVolumeState.ToGain(0.0));
        Assert.Equal(1.0, AudioVolumeState.ToGain(1.0));
    }

    [Fact]
    public void ToGain_LimitsTheVolume_AndIgnoresANumberThatIsNone()
    {
        Assert.Equal(1.0, AudioVolumeState.ToGain(7));
        Assert.Equal(0.0, AudioVolumeState.ToGain(-3));
        Assert.Equal(0.0, AudioVolumeState.ToGain(double.NaN));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ToGain_RefusesAPowerThatIsNotMoreThanZero(double power)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AudioVolumeState.ToGain(0.5, power));
    }

    [Fact]
    public void Gain_UsesTheEffectiveVolume_SoItIsZeroWhileMuted()
    {
        AudioVolumeState state = new AudioVolumeState(0.5);
        Assert.Equal(0.25, state.Gain(), 10);
        Assert.Equal(0.125, state.Gain(3), 10);

        state.IsMuted = true;
        Assert.Equal(0.0, state.Gain());
    }

    [Fact]
    public void ADerivedPlayer_GetsTheEffectiveVolume_ZeroWhileMuted()
    {
        OutputProbe player = new OutputProbe();

        player.Volume = 0.5;
        player.IsMuted = true;
        player.Volume = 0.8;      // changed while it is muted: the output still gets 0
        player.IsMuted = false;

        Assert.Equal(new[] { 0.5, 0.0, 0.0, 0.8 }, player.Sent);
    }
}
