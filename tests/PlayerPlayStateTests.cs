using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class PlayerPlayStateTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AnyPlayerCanChangeBetweenRecoveryBlockingRunningAndCarrying(int teamValue)
    {
        TeamId team = (TeamId)teamValue;
        var player = new PlayerEntity(null!,
            new PlayerSpawn(new Vector2(160f, 0f), 0, 0f, team));
        Assert.Equal(PlayerPlayState.Running, player.PlayState);

        player.SetPlayState(PlayerPlayState.Recovering);
        Assert.Equal(PlayerPlayState.Recovering, player.PlayState);
        Assert.True(player.CanRecoverBall);
        player.SetPlayState(PlayerPlayState.Blocking);
        Assert.True(player.CanRecoverBall); // A free blocker may scoop up a ball at their feet.

        player.BeginEngage(new Vector2(160f, 10f));
        Assert.Equal(PlayerPlayState.Blocking, player.PlayState);
        Assert.False(player.CanRecoverBall);

        player.EndEngage();
        Assert.Equal(PlayerPlayState.Running, player.PlayState);

        player.SetBallCarrier(true);
        Assert.Equal(PlayerPlayState.Carrying, player.PlayState);
        Assert.False(player.CanRecoverBall);
        player.SetPlayState(PlayerPlayState.Blocking);
        Assert.Equal(PlayerPlayState.Carrying, player.PlayState);

        player.SetBallCarrier(false);
        Assert.Equal(PlayerPlayState.Running, player.PlayState);
        player.KnockDown(DownEvent.LostBlock, 0.3f);
        Assert.Equal(PlayerPlayState.Downed, player.PlayState);
        Assert.False(player.CanRecoverBall);
        player.Reset(new Vector2(160f, 0f));
        Assert.Equal(PlayerPlayState.Running, player.PlayState);
    }
}
