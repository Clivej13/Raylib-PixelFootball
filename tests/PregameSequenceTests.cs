using RaylibPixelFootball.Application;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class PregameSequenceTests
{
    [Fact]
    public void PregameWaitsForWalkOffCaptainGatherAndArrival()
    {
        var sequence = new PregameSequence();
        sequence.Update(PregameSequence.SkylineSeconds
            + PregameSequence.StadiumSeconds
            + PregameSequence.FieldZoomSeconds
            + PregameSequence.WarmupSeconds);
        sequence.Update(10f, fieldClearComplete: false,
            captainsGathered: false, captainsArrived: false);
        Assert.Equal(PregameStage.FieldClear, sequence.Stage);
        Assert.False(sequence.IsComplete);

        sequence.Update(0.05f, fieldClearComplete: true,
            captainsGathered: false, captainsArrived: false);
        Assert.Equal(PregameStage.CaptainGather, sequence.Stage);
        sequence.Update(10f, fieldClearComplete: true,
            captainsGathered: false, captainsArrived: false);
        Assert.Equal(PregameStage.CaptainGather, sequence.Stage);
        sequence.Update(0.05f, fieldClearComplete: true,
            captainsGathered: true, captainsArrived: false);
        Assert.Equal(PregameStage.CaptainWalk, sequence.Stage);
        sequence.Update(10f, fieldClearComplete: true,
            captainsGathered: true, captainsArrived: false);
        Assert.Equal(PregameStage.CaptainWalk, sequence.Stage);
        sequence.Update(0.05f, fieldClearComplete: true,
            captainsGathered: true, captainsArrived: true);
        Assert.Equal(PregameStage.CoinZoom, sequence.Stage);
    }

    [Fact]
    public void WarmupsClearBeforeCaptainsArriveAndCameraZoomsIntoCoinFlip()
    {
        var sequence = new PregameSequence();
        Assert.Equal(PregameStage.Skyline, sequence.Stage);
        Assert.False(sequence.IsComplete);

        sequence.Update(PregameSequence.SkylineSeconds);
        Assert.Equal(PregameStage.Stadium, sequence.Stage);
        sequence.Update(PregameSequence.StadiumSeconds);
        Assert.Equal(PregameStage.FieldZoom, sequence.Stage);
        sequence.Update(PregameSequence.FieldZoomSeconds);
        Assert.Equal(PregameStage.Warmups, sequence.Stage);
        Assert.Equal(1f, sequence.PortraitZoom);

        sequence.Update(1.2f);
        Assert.Equal(PregameStage.Warmups, sequence.Stage);
        Assert.Equal(0f, sequence.PortraitZoom);
        sequence.Update(PregameSequence.WarmupSeconds - 1.2f);
        Assert.Equal(PregameStage.FieldClear, sequence.Stage);
        Assert.Equal(0f, sequence.PortraitZoom);

        sequence.Update(PregameSequence.FieldClearSeconds);
        Assert.Equal(PregameStage.CaptainGather, sequence.Stage);
        Assert.Equal(0f, sequence.PortraitZoom);
        sequence.Update(PregameSequence.CaptainGatherSeconds);
        Assert.Equal(PregameStage.CaptainWalk, sequence.Stage);
        sequence.Update(PregameSequence.CaptainWalkSeconds);
        Assert.Equal(PregameStage.CoinZoom, sequence.Stage);
        sequence.Update(PregameSequence.CoinZoomSeconds / 2f);
        Assert.InRange(sequence.PortraitZoom, 0.49f, 0.51f);
        sequence.Update(PregameSequence.CoinZoomSeconds / 2f);
        Assert.Equal(PregameStage.Complete, sequence.Stage);
        Assert.True(sequence.IsComplete);
        Assert.Equal(1f, sequence.PortraitZoom);

        sequence.Reset();
        Assert.Equal(PregameStage.Skyline, sequence.Stage);
        sequence.Skip();
        Assert.True(sequence.IsComplete);
    }
}
