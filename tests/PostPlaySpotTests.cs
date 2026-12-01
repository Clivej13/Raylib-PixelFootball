using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class PostPlaySpotTests
{
    [Fact]
    public void CarrierThrowsToOfficialWhoSpotsBallDuringPlayerChangeover()
    {
        var carrier = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(180f, 80f), 4, 0f, TeamId.Away));
        var officials = new RefereeCrew();
        officials.Reset(carrier.Position, -170f, 350f);
        var spot = new PostPlaySpot();
        spot.Begin(carrier, carrier.Position, officials, -170f, 350f);

        Assert.Equal(PostPlaySpotStage.Approach, spot.Stage);
        Assert.True(spot.BallVisible);
        Assert.Equal(carrier.Position, spot.BallPosition);
        for (int frame = 0; frame < 200 && spot.Stage == PostPlaySpotStage.Approach; frame++)
            spot.Update(0.05f, carrier.Position, -170f, 350f);
        Assert.Equal(PostPlaySpotStage.Throw, spot.Stage);
        Assert.Equal(PlayerAnimationKind.Throw, carrier.Animation);
        Assert.True(spot.BallVisible);

        for (int frame = 0; frame < 20 && !spot.BallReceived; frame++)
            spot.Update(0.05f, carrier.Position, -170f, 350f);
        Assert.True(spot.BallReceived);
        Assert.False(spot.Complete);

        for (int frame = 0; frame < 200 && !spot.Complete; frame++)
            spot.Update(0.05f, carrier.Position, -170f, 350f);
        Assert.True(spot.Complete);
        Assert.Equal(new Vector2(160f, 80f), spot.SpotPosition);
        Assert.Equal(spot.SpotPosition, spot.BallPosition);
        Assert.Null(officials.Spotter);
    }

    [Fact]
    public void LooseDeadBallCanBeSpottedWithoutAThrower()
    {
        var officials = new RefereeCrew();
        officials.Reset(new Vector2(160f, 80f), -170f, 350f);
        var spot = new PostPlaySpot();
        Vector2 deadBall = new(140f, 80f);
        spot.Begin(null, deadBall, officials, -170f, 350f);

        Assert.True(spot.BallVisible);
        Assert.Equal(deadBall, spot.BallPosition);
        for (int frame = 0; frame < 300 && !spot.Complete; frame++)
            spot.Update(0.05f, deadBall, -170f, 350f);
        Assert.True(spot.Complete);
        Assert.Equal(new Vector2(160f, 80f), spot.BallPosition);
    }
}
