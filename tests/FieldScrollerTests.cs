using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class FieldScrollerTests
{
    [Fact]
    public void FocusListFramesBallAndReturnerIncludingAnAdditionalFuturePlayer()
    {
        var scroller = new FieldScroller(180f, 40f, 12f);
        scroller.SetFieldBounds(-170f, 350f);
        scroller.FrameTargets([new System.Numerics.Vector2(160f, 150f),
            new System.Numerics.Vector2(140f, -82f)], 0f, immediate: true);

        Assert.True(scroller.ViewHeight > 180f);
        Assert.True(-82f - 12f >= scroller.Top);
        Assert.True(150f <= scroller.Top + scroller.ViewHeight);

        scroller.FrameTargets([new System.Numerics.Vector2(160f, 150f),
            new System.Numerics.Vector2(140f, -82f),
            new System.Numerics.Vector2(180f, -130f)], 0f);
        Assert.True(-130f - 12f >= scroller.Top);
        Assert.True(150f <= scroller.Top + scroller.ViewHeight);
    }

    [Fact]
    public void CameraNarrowsAtTheSameRateAcrossDifferentUpdateSteps()
    {
        var single = new FieldScroller(180f, 40f, 12f);
        var split = new FieldScroller(180f, 40f, 12f);
        foreach (FieldScroller scroller in new[] { single, split })
        {
            scroller.SetFieldBounds(-170f, 350f);
            scroller.FrameTargets([new System.Numerics.Vector2(160f, 150f),
                new System.Numerics.Vector2(160f, -82f)], 0f, immediate: true);
        }
        System.Numerics.Vector2[] close =
            [new(160f, -70f), new(160f, -82f)];
        single.FrameTargets(close, 0.5f);
        split.FrameTargets(close, 0.25f);
        split.FrameTargets(close, 0.25f);
        Assert.Equal(single.ViewHeight, split.ViewHeight);
        single.RestoreDefaultView(1f);
        Assert.Equal(180f, single.ViewHeight);
    }

    [Fact]
    public void CameraStaysStillUntilPlayerCrossesTheScreenBuffer()
    {
        var scroller = new FieldScroller(180f, 32f, 12f);
        scroller.SetFieldBounds(-170f, 350f);

        scroller.Follow(105f);
        scroller.Follow(44f); // Sprite top is exactly 32 units from the screen edge.
        Assert.Equal(0f, scroller.Top);

        scroller.Follow(32f);
        Assert.Equal(-12f, scroller.Top);
        Assert.Equal(32f, 32f - 12f - scroller.Top);

        scroller.Follow(80f);
        Assert.Equal(-12f, scroller.Top);

        scroller.Follow(145f);
        Assert.Equal(-3f, scroller.Top);
        Assert.Equal(32f, 180f - (145f - scroller.Top));
    }

    [Fact]
    public void ScoringDirectionScrollsEarlierOnlyWhileCarrierMovesTowardIt()
    {
        var south = new FieldScroller(180f, 32f, 12f, 28f);
        south.SetFieldBounds(-170f, 350f);
        south.Follow(121f, scoringDirection: 1, movingTowardScore: false);
        Assert.Equal(0f, south.Top);
        south.Follow(121f, scoringDirection: 1, movingTowardScore: true);
        Assert.Equal(1f, south.Top);

        var north = new FieldScroller(180f, 32f, 12f, 28f);
        north.SetFieldBounds(-170f, 350f);
        north.Follow(70f, scoringDirection: -1, movingTowardScore: false);
        Assert.Equal(0f, north.Top);
        north.Follow(70f, scoringDirection: -1, movingTowardScore: true);
        Assert.Equal(-2f, north.Top);
    }

    [Fact]
    public void LargerScoringLeadKeepsCarrierJustAboveMidScreen()
    {
        var south = new FieldScroller(180f, 40f, 12f, 65f);
        south.SetFieldBounds(-170f, 350f);
        south.Follow(76f, scoringDirection: 1, movingTowardScore: true);
        Assert.Equal(75f, 76f - south.Top);

        var north = new FieldScroller(180f, 40f, 12f, 65f);
        north.SetFieldBounds(-170f, 350f);
        north.Follow(116f, scoringDirection: -1, movingTowardScore: true);
        Assert.Equal(117f, 116f - north.Top);
    }

    [Fact]
    public void ScoringLeadStillStopsAtFieldBounds()
    {
        var scroller = new FieldScroller(180f, 40f, 12f, 28f);
        scroller.SetFieldBounds(-170f, 350f);
        scroller.Follow(-300f, scoringDirection: -1, movingTowardScore: true);
        Assert.Equal(-170f, scroller.Top);
        scroller.Follow(500f, scoringDirection: 1, movingTowardScore: true);
        Assert.Equal(170f, scroller.Top);
    }

    [Fact]
    public void CameraStopsAtFieldBoundsAndResetsForANewGame()
    {
        var scroller = new FieldScroller(180f, 32f, 12f);
        scroller.SetFieldBounds(-170f, 350f);

        scroller.Follow(-300f);
        Assert.Equal(-170f, scroller.Top);

        scroller.Follow(500f);
        Assert.Equal(170f, scroller.Top);

        scroller.Reset();
        Assert.Equal(0f, scroller.Top);
    }
}
