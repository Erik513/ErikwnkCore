using Xunit;

namespace ErikwnkCore.Tests;

public class AudioVolumeSnapshotTests
{
    [Fact]
    public void CaptureAndApply_BringBackTheVolumeAndTheMute()
    {
        AudioVolumeState source = new AudioVolumeState(0.4, true);
        AudioVolumeSnapshot snapshot = AudioVolumeSnapshot.Capture(source);
        AudioVolumeState target = new AudioVolumeState();

        snapshot.Apply(target);

        Assert.Equal(0.4, target.Volume);
        Assert.True(target.IsMuted);
    }

    [Fact]
    public void ANaNVolume_IsIgnored_AndNullThrows()
    {
        AudioVolumeState target = new AudioVolumeState(0.7);

        new AudioVolumeSnapshot { Volume = double.NaN, IsMuted = true }.Apply(target);

        Assert.Equal(0.7, target.Volume);
        Assert.True(target.IsMuted);
        Assert.Throws<System.ArgumentNullException>(() => AudioVolumeSnapshot.Capture(null!));
    }
}
