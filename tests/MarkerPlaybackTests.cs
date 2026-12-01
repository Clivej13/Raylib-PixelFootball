using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class MarkerPlaybackTests
{
    [Fact]
    public void SixteenFramesLoopByElapsedTimeRegardlessOfUpdateSize()
    {
        var oneStep = new MarkerPlayback();
        var manySteps = new MarkerPlayback();

        oneStep.Update(0.5f);
        for (int frame = 0; frame < 10; frame++)
            manySteps.Update(0.05f);
        Assert.Equal(8, oneStep.Frame);
        Assert.Equal(oneStep.Frame, manySteps.Frame);

        oneStep.Update(0.5f);
        Assert.Equal(0, oneStep.Frame);
        oneStep.Update(0.125f);
        Assert.Equal(2, oneStep.Frame);
        oneStep.Reset();
        Assert.Equal(0, oneStep.Frame);
    }

    [Fact]
    public void InvalidElapsedTimeDoesNotAdvanceTheSheet()
    {
        var playback = new MarkerPlayback();
        Assert.Throws<ArgumentOutOfRangeException>(() => playback.Update(-0.01f));
        Assert.Throws<ArgumentOutOfRangeException>(() => playback.Update(float.NaN));
        Assert.Equal(0, playback.Frame);
    }
}
