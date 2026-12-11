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
    public void OfficialWaitsForPileToClearWhileOtherPlayersLeave()
    {
        var carrier = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(180f, 80f), 4, 0f, TeamId.Away));
        var tackler = new PlayerEntity(null!, new PlayerSpawn(
            carrier.Position, 0, 0f, TeamId.Home));
        var teammate = new PlayerEntity(null!, new PlayerSpawn(
            new Vector2(220f, 100f), 4, 0f, TeamId.Away));
        PlayerEntity[] players = [carrier, tackler, teammate];
        var pile = new PileRecoveryQueue();
        pile.Register([carrier, tackler]);
        carrier.JoinRecoveryQueue(pile);
        tackler.JoinRecoveryQueue(pile);
        carrier.KnockDown(DownEvent.Tackled, 4f);
        tackler.KnockDown(DownEvent.MadeTackle, 0.2f);

        var officials = new RefereeCrew();
        officials.Reset(carrier.Position, -170f, 350f);
        var spot = new PostPlaySpot();
        spot.Begin(carrier, carrier.Position, officials, -170f, 350f);
        var exits = new PostPlayExit();
        exits.Begin(players, [], [], -170f, 350f,
            player => new Vector2(player.Team == TeamId.Home ? 24f : 296f,
                player.Position.Y));

        Vector2 carrierStart = carrier.Position;
        Vector2 teammateStart = teammate.Position;
        for (int frame = 0; frame < 5; frame++)
        {
            exits.Update(0.05f, -170f, 350f, players,
                heldPlayer: spot.BallReceived ? null : carrier);
            spot.Update(0.05f, carrier.Position, -170f, 350f);
        }
        Assert.Equal(carrierStart, carrier.Position);
        Assert.NotEqual(teammateStart, teammate.Position);
        Assert.False(spot.BallReceived);

        for (int frame = 0; frame < 200 && !officials.SpotterArrived; frame++)
        {
            exits.Update(0.05f, -170f, 350f, players, heldPlayer: carrier);
            spot.Update(0.05f, carrier.Position, -170f, 350f);
        }
        Assert.True(officials.SpotterArrived);
        Assert.True(carrier.IsDowned);
        Assert.Equal(PostPlaySpotStage.Approach, spot.Stage);
        Assert.False(spot.BallReceived);
        Assert.False(exits.HasExited(carrier));

        bool sawThrow = false;
        for (int frame = 0; frame < 600
            && (!spot.Complete || exits.RemainingCount > 0); frame++)
        {
            exits.Update(0.05f, -170f, 350f, players,
                heldPlayer: spot.BallReceived ? null : carrier);
            spot.Update(0.05f, carrier.Position, -170f, 350f);
            sawThrow |= spot.Stage == PostPlaySpotStage.Throw;
        }
        Assert.True(sawThrow);
        Assert.True(spot.Complete);
        Assert.True(exits.HasExited(carrier));
        Assert.Equal(0, exits.RemainingCount);
    }

    [Fact]
    public void OfficialCarriesTouchbackBallToTheRequestedSpot()
    {
        var officials = new RefereeCrew();
        officials.Reset(new Vector2(160f, -112f), -170f, 350f);
        var spot = new PostPlaySpot();
        Vector2 deadBall = new(160f, -170f);
        Vector2 target = new(160f, 16.5f);
        spot.Begin(null, deadBall, officials, -170f, 350f,
            requestedSpot: target);

        Assert.Equal(target, spot.SpotPosition);
        for (int frame = 0; frame < 400 && !spot.Complete; frame++)
            spot.Update(0.05f, deadBall, -170f, 350f);
        Assert.True(spot.Complete);
        Assert.Equal(target, spot.BallPosition);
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
