using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class ScrimmageHuddleTests
{
    [Fact]
    public void QuarterbackIsCenteredInsideTheOffensiveHuddle()
    {
        var spot = new Vector2(160f, 0f);
        Vector2 qb = ScrimmageHuddleLayout.Offense(
            spot, 1, -1, 10, -170f, 350f);
        Vector2[] teammates = Enumerable.Range(0, 10)
            .Select(index => ScrimmageHuddleLayout.Offense(
                spot, 1, index, 10, -170f, 350f)).ToArray();

        Assert.Equal(new Vector2(160f, -30f), qb);
        Assert.All(teammates, teammate =>
            Assert.InRange(Vector2.Distance(teammate, qb), 21.99f, 22.01f));
        Assert.True(teammates.MinBy(teammate => teammate.X).X < qb.X);
        Assert.True(teammates.MaxBy(teammate => teammate.X).X > qb.X);
    }

    [Fact]
    public void CornersWaitOnTheirReceiversSidesUntilReceiversBreak()
    {
        var spot = new Vector2(160f, 0f);
        Vector2 left = ScrimmageHuddleLayout.CornerWait(
            spot, 1, -23f, -170f, 350f);
        Vector2 right = ScrimmageHuddleLayout.CornerWait(
            spot, 1, 23f, -170f, 350f);
        Vector2 receiverHuddle = ScrimmageHuddleLayout.Offense(
            spot, 1, 0, 10, -170f, 350f);

        Assert.True(left.X < spot.X);
        Assert.True(right.X > spot.X);
        Assert.False(ScrimmageHuddleLayout.ReceiverHasBroken(
            receiverHuddle + new Vector2(11f, 0f), receiverHuddle));
        Assert.True(ScrimmageHuddleLayout.ReceiverHasBroken(
            receiverHuddle + new Vector2(12f, 0f), receiverHuddle));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void HuddlesStayWithinFieldNearEitherGoal(int direction)
    {
        float top = -170f;
        float bottom = 350f;
        float spotY = direction > 0 ? bottom - 18f : top + 18f;
        var spot = new Vector2(160f, spotY);
        foreach (int index in Enumerable.Range(-1, 11))
        {
            Vector2 position = ScrimmageHuddleLayout.Offense(
                spot, direction, index, 10, top, bottom);
            Assert.InRange(position.Y, top, bottom);
        }
        foreach (int index in Enumerable.Range(-1, 9))
        {
            Vector2 position = ScrimmageHuddleLayout.Defense(
                spot, direction, index, 8, top, bottom);
            Assert.InRange(position.Y, top, bottom);
        }
    }

    [Fact]
    public void DeadBallCameraCentersTheBall()
    {
        var camera = new FieldScroller(180f, 40f, 12f);
        camera.SetFieldBounds(-170f, 350f);
        camera.CenterOn(100f);
        Assert.Equal(10f, camera.Top);
    }
}
