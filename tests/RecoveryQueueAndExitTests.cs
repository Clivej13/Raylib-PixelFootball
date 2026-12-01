using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class RecoveryQueueAndExitTests
{
    [Fact]
    public void ThreePlayerPileGetsUpFromTopToBottomOnlyAfterEachMovesClear()
    {
        PlayerEntity bottom = NewPlayer(TeamId.Away);
        PlayerEntity middle = NewPlayer(TeamId.Home);
        PlayerEntity top = NewPlayer(TeamId.Home);
        PlayerEntity[] field = [bottom, middle, top];
        var queue = new PileRecoveryQueue();
        queue.Register(field);
        foreach (PlayerEntity player in field)
        {
            player.JoinRecoveryQueue(queue);
            player.KnockDown(DownEvent.MadeTackle, 0.2f);
        }
        Assert.Equal(2, queue.Depth(top));
        Assert.False(queue.CanGetUp(bottom));

        top.AnimateInPlace(2f, field);
        middle.AnimateInPlace(2f, field);
        bottom.AnimateInPlace(2f, field);
        Assert.False(top.IsDowned);
        Assert.True(middle.IsDowned);
        Assert.True(bottom.IsDowned);

        top.MoveEngaged(new Vector2(20f, 0f), -170f, 350f);
        middle.AnimateInPlace(2f, field);
        bottom.AnimateInPlace(2f, field);
        Assert.False(middle.IsDowned);
        Assert.True(bottom.IsDowned);

        middle.MoveEngaged(new Vector2(-20f, 0f), -170f, 350f);
        bottom.AnimateInPlace(2f, field);
        Assert.False(bottom.IsDowned);
    }

    [Fact]
    public void RosterPlayersWalkFromSidelinesIntoKickoffFormation()
    {
        PlayerSpawn[] formation = FieldPopulation.CreateField().ToArray();
        PlayerEntity[] players = formation.Select((spawn, index) =>
            new PlayerEntity(null!, new PlayerSpawn(
                new Vector2(index < 11 ? 12f : 308f, spawn.Position.Y),
                spawn.DirectionIndex, 0f, spawn.Team),
                PlayerAnimationKind.Idle)).ToArray();
        Vector2[] starts = players.Select(player => player.Position).ToArray();
        var entrance = new PostPlayExit();
        entrance.Begin(players, [], [], -170f, 350f,
            player => formation[Array.IndexOf(players, player)].Position);

        entrance.Update(0.05f, -170f, 350f, players,
            openLanes: true, speedMultiplier: 3f);
        Assert.Contains(players.Select((player, index) => (player, index)),
            item => item.player.Position != starts[item.index]
                && item.player.Position != formation[item.index].Position);
        for (int frame = 0; frame < 800 && entrance.RemainingCount > 0; frame++)
            entrance.Update(0.05f, -170f, 350f, players,
                openLanes: true, speedMultiplier: 3f);
        Assert.Equal(0, entrance.RemainingCount);
        Assert.All(players.Select((player, index) => (player, index)),
            item => Assert.True(Vector2.Distance(item.player.Position,
                formation[item.index].Position) <= 2f));
    }

    [Fact]
    public void EmptyNextPlayRostersSendAllTwentyTwoPlayersToTheirOwnSidelines()
    {
        PlayerEntity[] field = FieldPopulation.CreateField()
            .Select(spawn => new PlayerEntity(null!, spawn, PlayerAnimationKind.Run))
            .ToArray();
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);
        Assert.Equal(22, exits.RemainingCount);
        for (int frame = 0; frame < 800 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);

        Assert.Equal(0, exits.RemainingCount);
        Assert.Equal(0, exits.YieldCount);
        Assert.All(field, player => Assert.True(exits.HasExited(player)));
        Assert.All(field.Where(player => player.Team == TeamId.Home),
            player => Assert.True(player.Position.X <= 32f));
        Assert.All(field.Where(player => player.Team == TeamId.Away),
            player => Assert.True(player.Position.X >= 288f));
    }

    [Fact]
    public void TacklerWalksClearBeforeCarrierCanRiseAndBothExit()
    {
        PlayerEntity carrier = NewPlayer(TeamId.Away);
        PlayerEntity tackler = NewPlayer(TeamId.Home);
        PlayerEntity[] field = [carrier, tackler];
        var queue = new PileRecoveryQueue();
        queue.Register(field);
        foreach (PlayerEntity player in field) player.JoinRecoveryQueue(queue);
        carrier.KnockDown(DownEvent.Tackled, 1.1f);
        tackler.KnockDown(DownEvent.MadeTackle, 0.2f);
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);

        bool carrierRose = false;
        for (int frame = 0; frame < 500 && exits.RemainingCount > 0; frame++)
        {
            exits.Update(0.05f, -170f, 350f, field);
            if (!carrier.IsDowned && !carrierRose)
            {
                carrierRose = true;
                Assert.False(tackler.IsDowned);
                Assert.True(Vector2.Distance(carrier.Position, tackler.Position)
                    >= PlayerCollision.MinimumSeparation);
            }
        }
        Assert.True(carrierRose);
        Assert.Equal(0, exits.RemainingCount);
    }

    [Fact]
    public void DepartingPlayerWalksToItsPositionGroupBeforeExiting()
    {
        PlayerEntity player = new(null!,
            new PlayerSpawn(new Vector2(160f, 100f), 0, 0f, TeamId.Home),
            PlayerAnimationKind.Run);
        Vector2 groupSpot = new(12f, -110f);
        var exits = new PostPlayExit();
        exits.Begin([player], [], [], -170f, 350f, _ => groupSpot);
        for (int frame = 0; frame < 500 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, [player]);
        Assert.Equal(0, exits.RemainingCount);
        Assert.True(Vector2.Distance(player.Position, groupSpot) <= 2f);
        Assert.Equal(PlayerAnimationKind.Idle, player.Animation);
    }

    [Fact]
    public void OpposingPlayersInSameExitLaneWalkAroundEachOther()
    {
        PlayerEntity home = new(null!, new PlayerSpawn(new Vector2(155f, 100f), 0, 0f, TeamId.Home), PlayerAnimationKind.Run);
        PlayerEntity away = new(null!, new PlayerSpawn(new Vector2(145f, 100f), 0, 0f, TeamId.Away), PlayerAnimationKind.Run);
        PlayerEntity[] field = [home, away];
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);
        for (int frame = 0; frame < 500 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.Equal(0, exits.RemainingCount);
    }

    [Fact]
    public void OverlappingStandingPlayersSeparateAndExit()
    {
        PlayerEntity home = NewPlayer(TeamId.Home);
        PlayerEntity away = NewPlayer(TeamId.Away);
        PlayerEntity[] field = [home, away];
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);
        for (int frame = 0; frame < 500 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.Equal(0, exits.RemainingCount);
        Assert.True(Vector2.Distance(home.Position, away.Position) >= PlayerCollision.MinimumSeparation);
    }

    [Fact]
    public void CrowdedMidfieldGroupAllReachSidelines()
    {
        PlayerEntity[] field = Enumerable.Range(0, 12)
            .Select(index => new PlayerEntity(null!,
                new PlayerSpawn(new Vector2(148f + (index % 3) * 4f,
                    96f + (index / 3) * 5f), 0, 0f,
                    index < 6 ? TeamId.Home : TeamId.Away),
                PlayerAnimationKind.Run))
            .ToArray();
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);
        for (int frame = 0; frame < 800 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.True(exits.RemainingCount == 0,
            string.Join("; ", field.Where(player => !exits.HasExited(player))
                .Select(player => $"{player.Team}:{player.Position}")));
    }

    [Fact]
    public void TacklerOverlappingStandingTeammateCanClearCarrier()
    {
        PlayerEntity carrier = NewPlayer(TeamId.Away);
        PlayerEntity tackler = NewPlayer(TeamId.Home);
        PlayerEntity teammate = NewPlayer(TeamId.Home);
        PlayerEntity[] field = [carrier, tackler, teammate];
        var queue = new PileRecoveryQueue();
        queue.Register([carrier, tackler]);
        carrier.JoinRecoveryQueue(queue);
        tackler.JoinRecoveryQueue(queue);
        carrier.KnockDown(DownEvent.Tackled, 0.2f);
        tackler.KnockDown(DownEvent.MadeTackle, 0.2f);
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);
        for (int frame = 0; frame < 600 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.Equal(0, exits.RemainingCount);
        Assert.False(carrier.IsDowned);
    }

    [Fact]
    public void StalledWalkOffPairYieldsThenBothRecoverAndExit()
    {
        PlayerEntity walker = At(160f, 100f);
        PlayerEntity blocker = At(152f, 100f);
        PlayerEntity north = At(160f, 92f);
        PlayerEntity south = At(160f, 108f);
        PlayerEntity[] field = [walker, blocker, north, south];
        var exits = new PostPlayExit();
        exits.Begin(field, [north, south], [], -170f, 350f);
        blocker.BeginEngage(); // Simulate an unexpected engagement during walk-off.

        for (int frame = 0; frame < 100 && exits.YieldCount == 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.Equal(1, exits.YieldCount);
        Assert.Same(walker, exits.LastYieldPair!.Value.Walker);
        Assert.Same(blocker, exits.LastYieldPair!.Value.Yielded);
        Assert.True(blocker.IsDowned);

        bool walkedPastWhileDown = false;
        for (int frame = 0; frame < 800 && exits.RemainingCount > 0; frame++)
        {
            exits.Update(0.05f, -170f, 350f, field);
            walkedPastWhileDown |= blocker.IsDowned
                && walker.Position.X < blocker.Position.X;
        }
        Assert.Equal(0, exits.RemainingCount);
        Assert.True(walkedPastWhileDown);
        Assert.False(blocker.IsDowned);
        Assert.False(north.IsDowned);
        Assert.False(south.IsDowned);
    }

    [Fact]
    public void LingeringEngagementsDoNotTrapPlayersAfterThePlay()
    {
        PlayerEntity home = new(null!,
            new PlayerSpawn(new Vector2(210f, 100f), 0, 0f, TeamId.Home),
            PlayerAnimationKind.Run);
        PlayerEntity away = new(null!,
            new PlayerSpawn(new Vector2(220f, 100f), 4, 0f, TeamId.Away),
            PlayerAnimationKind.Run);
        home.BeginEngage(away.Position);
        away.BeginEngage(home.Position);
        PlayerEntity[] field = [home, away];
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f);
        for (int frame = 0; frame < 500 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.Equal(0, exits.RemainingCount);
    }

    [Fact]
    public void NextPlaySelectionKeepsSelectedPlayersOnTheField()
    {
        PlayerEntity home = NewPlayer(TeamId.Home);
        PlayerEntity away = NewPlayer(TeamId.Away);
        var exits = new PostPlayExit();
        exits.Begin([home, away], [home], [away], -170f, 350f);
        Assert.Equal(0, exits.RemainingCount);
        exits.Reset();
        Assert.False(exits.Active);
    }

    private static PlayerEntity At(float x, float y) =>
        new(null!, new PlayerSpawn(new Vector2(x, y), 0, 0f, TeamId.Home),
            PlayerAnimationKind.Run);

    private static PlayerEntity NewPlayer(TeamId team) =>
        new(null!, new PlayerSpawn(new Vector2(100f, 100f), 0, 0f, team),
            PlayerAnimationKind.Run);
}
