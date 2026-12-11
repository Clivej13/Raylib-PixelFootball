using System.Buffers.Binary;
using RaylibPixelFootball.Application;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class GameFlowTests
{
    [Fact]
    public void PregameCoinFlipAndKickoffAreDistinctStates()
    {
        var flow = new GameFlow();
        Assert.Equal(GameState.MainMenu, flow.State);

        flow.StartPregame();
        Assert.Equal(GameState.Pregame, flow.State);
        flow.BeginCoinFlip();
        Assert.Equal(GameState.CoinFlip, flow.State);
        flow.BeginKickoff();
        Assert.Equal(GameState.Game, flow.State);
        Assert.Equal(GamePhase.Kickoff, flow.Phase);
        Assert.True(flow.IsKickoffRoleSelection);
        Assert.False(flow.IsFieldVisible);

        Assert.Throws<InvalidOperationException>(flow.StartKickoffLineup);
        flow.ChooseKickoffRole();
        Assert.True(flow.IsKickoffSelection);
        Assert.Throws<InvalidOperationException>(flow.StartKickoffPlay);
        flow.StartKickoffLineup();
        Assert.True(flow.IsKickoffLineup);
        Assert.True(flow.IsFieldVisible);
        Assert.False(flow.UsesGameplayCamera);
        flow.StartKickoffPlay();
        Assert.True(flow.IsKickoffLive);
        Assert.True(flow.IsFieldVisible);
        Assert.True(flow.UsesGameplayCamera);
        flow.Pause();
        Assert.Equal(GameState.Paused, flow.State);
        Assert.True(flow.IsFieldVisible);
        flow.Resume();
        Assert.True(flow.IsKickoffLive);
        flow.ReplayKickoff();
        Assert.True(flow.IsKickoffRoleSelection);
        flow.ChooseKickoffRole();
        Assert.True(flow.IsKickoffSelection);
        flow.ReturnToMenu();
        Assert.Equal(GameState.MainMenu, flow.State);
    }

    [Fact]
    public void CoinCallResolvesAfterTimedTossAndCanBeReset()
    {
        var first = new CoinFlip(new Random(12));
        var replay = new CoinFlip(new Random(12));
        first.Choose(CoinSide.Tails);
        replay.Choose(CoinSide.Tails);
        first.Flip();
        replay.Flip();
        Assert.Equal(replay.Result, first.Result);
        Assert.Equal(first.Result == first.Call ? TeamId.Away : TeamId.Home,
            first.Winner);
        Assert.False(first.ReadyToContinue);
        first.Update(CoinFlip.TossSeconds / 2f);
        Assert.False(first.ReadyToContinue);
        first.Update(CoinFlip.TossSeconds / 2f);
        Assert.True(first.ReadyToContinue);
        Assert.False(first.ShouldAutoContinue);
        Assert.Equal(first.Result, first.VisibleSide);
        first.Update(CoinFlip.ResultHoldSeconds - 0.01f);
        Assert.False(first.ShouldAutoContinue);
        first.Update(0.01f);
        Assert.True(first.ShouldAutoContinue);
        first.Reset();
        Assert.False(first.ShouldAutoContinue);
        Assert.Null(first.Result);
        Assert.Equal(CoinSide.Heads, first.Call);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EachTeamHasFiveActiveStartingCaptains(int teamValue)
    {
        TeamRoster roster = TeamRoster.Load((TeamId)teamValue);
        Assert.Equal(5, roster.Captains.Count);
        Assert.All(roster.Captains, captain =>
        {
            Assert.True(captain.Starter);
            Assert.True(captain.GameDayActive);
        });
        Assert.Equal(5, roster.Captains.Select(captain => captain.Position)
            .Distinct().Count());
    }

    [Theory]
    [InlineData("Coin", "football_coin_heads.png")]
    [InlineData("Coin", "football_coin_tails.png")]
    public void CoinArtworkHasSquareHorizontalFrames(string folder, string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            folder, file);
        using var stream = File.OpenRead(path);
        byte[] header = new byte[24];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 },
            header[..8]);
        int width = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4));
        int height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4));
        Assert.True(width >= height && height > 0 && width % height == 0,
            $"{file} has {width}x{height} pixels.");
    }
}
