using System.Numerics;
using RaylibPixelFootball.Application;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class ScrimmageFlowTests
{
    [Fact]
    public void CompletedKickoffLeadsToScrimmageSelectionLineupAndLivePlay()
    {
        var flow = new GameFlow();
        flow.StartPregame();
        flow.BeginCoinFlip();
        flow.BeginKickoff();
        flow.ChooseKickoffRole();
        flow.StartKickoffLineup();
        flow.StartKickoffPlay();

        flow.BeginScrimmage();
        Assert.True(flow.IsScrimmageSelection);
        Assert.True(flow.IsFieldVisible);
        Assert.True(flow.UsesGameplayCamera);
        Assert.Throws<InvalidOperationException>(flow.StartScrimmagePlay);
        flow.StartScrimmageLineup();
        Assert.True(flow.IsScrimmageLineup);
        Assert.True(flow.UsesGameplayCamera);
        flow.StartScrimmagePlay();
        Assert.True(flow.IsScrimmageLive);
        flow.Pause();
        flow.Resume();
        Assert.True(flow.IsScrimmageLive);
        flow.NextScrimmagePlay();
        Assert.True(flow.IsScrimmageSelection);
    }

    [Theory]
    [InlineData(4, 35f)]
    [InlineData(5, 40f)]
    public void KickoffSpecialSpotsAreMeasuredFromReceivingGoal(
        int reasonValue, float yards)
    {
        ScrimmageSpot? spot = KickoffScrimmageSpot.Resolve(
            (KickoffEndReason)reasonValue,
            null, new Vector2(48f, -170f), -170f, 350f);
        Assert.NotNull(spot);
        Assert.Equal(TeamId.Away, spot.Value.Possession);
        Assert.Equal(160f, spot.Value.Position.X);
        float goal = -170f + FieldPlayBounds.EndZoneInset;
        Assert.InRange(spot.Value.Position.Y,
            goal + yards * PlayerEntity.WorldUnitsPerYard - 0.001f,
            goal + yards * PlayerEntity.WorldUnitsPerYard + 0.001f);
    }

    [Fact]
    public void InboundsReturnKeepsCarrierPossessionAndDeadBallYardLine()
    {
        ScrimmageSpot? spot = KickoffScrimmageSpot.Resolve(
            KickoffEndReason.Tackled, TeamId.Home,
            new Vector2(245f, 80f), -170f, 350f);
        Assert.Equal(TeamId.Home, spot!.Value.Possession);
        Assert.Equal(new Vector2(160f, 80f), spot.Value.Position);
        Assert.Null(KickoffScrimmageSpot.Resolve(
            KickoffEndReason.EndZone, TeamId.Away,
            new Vector2(160f, 290f), -170f, 350f));
    }

    [Fact]
    public void MatchupUsesEachTeamsSharedBookAndPlayerSide()
    {
        var offense = new ScrimmageMatchup(TeamId.Away, TeamId.Away);
        var defense = new ScrimmageMatchup(TeamId.Away, TeamId.Home);
        Assert.Equal(FormationSide.Offense, offense.PlayerSide);
        Assert.Equal("ace-a-gap", offense.PlayerPlay.Id);
        Assert.Equal(FormationSide.Defense, defense.PlayerSide);
        Assert.Equal("cover-2-man", defense.PlayerPlay.Id);
        Assert.Equal(TeamId.Away, defense.OffenseTeam);
        Assert.Equal(TeamId.Home, defense.DefenseTeam);
    }

    [Fact]
    public void AGapRunSnapsHandsOffAndEndsWithADeadBall()
    {
        var matchup = new ScrimmageMatchup(TeamId.Away, TeamId.Away);
        var spot = new Vector2(160f, 0f);
        var offense = CreatePlayers(matchup.OffenseFormation,
            matchup.OffenseTeam, spot);
        var defense = CreatePlayers(matchup.DefenseFormation,
            matchup.DefenseTeam, spot);
        var drive = new ScrimmageDrive(matchup, spot,
            offense, defense, -170f, 350f,
            new ActionResolver(new RepeatingRolls(6, 1)));
        Assert.Equal(ScrimmagePhase.PreSnap, drive.Phase);
        Assert.Equal(spot, drive.BallPosition);

        drive.Snap();
        Assert.Equal(ScrimmagePhase.Handoff, drive.Phase);
        Assert.Same(drive.Quarterback, drive.Carrier);
        drive.Update(null, 0.71f);
        Assert.Equal(ScrimmagePhase.Run, drive.Phase);
        Assert.Same(drive.RunningBack, drive.Carrier);
        bool sawBlock = false;
        bool sawResolution = false;
        bool sawBlockWin = false;
        for (int frame = 0; frame < 260 && !drive.Complete; frame++)
        {
            drive.Update(null, 0.05f);
            sawBlock |= drive.ActiveBlockCount > 0;
            sawResolution |= drive.LastBlockResult is not null;
            sawBlockWin |= drive.LastBlockExchange is
                BlockExchangeOutcome.BlockerGainsGround
                or BlockExchangeOutcome.BlockerPancakes;
        }
        Assert.True(sawBlock);
        Assert.True(sawResolution);
        Assert.True(sawBlockWin);
        Assert.NotNull(drive.LastTackleResult);
        Assert.True(drive.Complete);
        Assert.False(drive.RunningBack.HasBall);
    }

    [Theory]
    [InlineData(6, 1, true)]
    [InlineData(1, 6, false)]
    public void ScrimmageTackleUsesTheGradedTackleHandler(
        int firstRoll, int secondRoll, bool completed)
    {
        var matchup = new ScrimmageMatchup(TeamId.Away, TeamId.Home);
        var spot = new Vector2(160f, 0f);
        var offense = CreatePlayers(matchup.OffenseFormation,
            matchup.OffenseTeam, spot);
        var defense = CreatePlayers(matchup.DefenseFormation,
            matchup.DefenseTeam, spot);
        defense["LB-M"].Reset(offense["RB"].Position
            + new Vector2(0f, 7f));
        var drive = new ScrimmageDrive(matchup, spot,
            offense, defense, -170f, 350f,
            new ActionResolver(new RepeatingRolls(firstRoll, secondRoll)));
        drive.Snap();
        drive.Update(null, 0.71f);
        drive.Update(null, 0.05f);

        Assert.NotNull(drive.LastTackleResult);
        Assert.Equal(completed, drive.Complete);
        Assert.Equal(completed, drive.RunningBack.IsDowned);
        if (!completed)
            Assert.True(defense["LB-M"].IsDowned);
    }

    private sealed class RepeatingRolls(int first, int second) : IActionRandom
    {
        private bool _first = true;
        public int NextInclusive(int minimum, int maximum)
        {
            int result = _first ? first : second;
            _first = !_first;
            return result;
        }
    }

    private static Dictionary<string, PlayerEntity> CreatePlayers(
        ScrimmageFormation formation, TeamId team, Vector2 spot)
    {
        return formation.Slots.ToDictionary(slot => slot.Id, slot =>
            new PlayerEntity(null!, new PlayerSpawn(
                slot.WorldPosition(spot, 1), 0, 0f, team)));
    }
}
