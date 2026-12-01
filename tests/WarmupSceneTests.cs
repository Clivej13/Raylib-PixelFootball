using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class WarmupSceneTests
{
    [Fact]
    public void AllRosterPlayersQueueRunDrillsAndLeaveBeforeCaptainsArrive()
    {
        RosterActor[] actors = NewActors();
        var scene = new WarmupScene(actors);
        scene.Begin(-170f);

        Assert.Equal(106, scene.Actors.Count);
        Assert.Equal(18, scene.QueueCount);
        Assert.Equal(106, actors.Select(actor => actor.Player.Position).Distinct().Count());
        AssertOverviewVisible(actors);
        AssertOnGrass(actors);
        Assert.All(actors, actor =>
        {
            Assert.InRange(actor.Player.Position.X, 48f, 272f);
            Assert.True(actor.Roster.Team == TeamId.Away
                ? actor.Player.Position.Y < 90f
                : actor.Player.Position.Y > 90f);
            Assert.False(actor.Player.IsDowned);
        });

        RosterActor firstQuarterback = actors.Single(actor =>
            actor.Roster.Team == TeamId.Away
            && actor.Member.Position == RosterPosition.QB && actor.Member.Depth == 1);
        RosterActor secondQuarterback = actors.Single(actor =>
            actor.Roster.Team == TeamId.Away
            && actor.Member.Position == RosterPosition.QB && actor.Member.Depth == 2);
        Vector2 firstStart = firstQuarterback.Player.Position;
        scene.Update(0.5f, -170f, 350f);
        Assert.True(firstQuarterback.Player.Position.Y > firstStart.Y);

        scene.Update(2.6f, -170f, 350f);
        Assert.Equal(4, scene.VisibleBalls().Count());
        AssertOverviewVisible(actors);
        AssertOnGrass(actors);
        Assert.Equal(2, scene.VisibleBalls().Count(ball => ball.Position.Y < 90f));
        Assert.Equal(2, scene.VisibleBalls().Count(ball => ball.Position.Y > 90f));
        Assert.Equal(PlayerAnimationKind.Throw, firstQuarterback.Player.Animation);
        Assert.All(actors, actor => Assert.False(actor.Player.IsDowned));

        scene.Update(WarmupScene.CycleSeconds - 3.1f + 0.05f, -170f, 350f);
        Assert.True(secondQuarterback.Player.Position.Y >
            firstQuarterback.Player.Position.Y);
        Assert.Equal(106, actors.Select(actor => actor.Player.Position).Distinct().Count());
        AssertOnGrass(actors);

        scene.BeginClear();
        Assert.Empty(scene.VisibleBalls());
        PlayerEntity[] players = actors.Select(actor => actor.Player).ToArray();
        var exits = new PostPlayExit();
        exits.Begin(players, [], [], -170f, 350f,
            player => actors.Single(actor => ReferenceEquals(actor.Player, player))
                .SidelinePosition(-170f));
        Vector2 start = firstQuarterback.Player.Position;
        exits.Update(0.05f, -170f, 350f, players,
            openLanes: true, speedMultiplier: 1.5f);
        Assert.True(Vector2.Distance(firstQuarterback.Player.Position, start) > 0f);
        Assert.False(exits.HasExited(firstQuarterback.Player));
        for (int frame = 0; frame < 800 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, players,
                openLanes: true, speedMultiplier: 1.5f);
        Assert.Equal(0, exits.RemainingCount);
        Assert.All(actors, actor =>
        {
            Assert.True(Vector2.Distance(actor.Player.Position,
                actor.SidelinePosition(-170f)) <= 2f);
            Assert.Equal(PlayerAnimationKind.Idle, actor.Player.Animation);
        });
    }

    [Fact]
    public void DrillRoutesHaveTheSamePositionsAcrossUpdateSizes()
    {
        RosterActor[] coarseActors = NewActors();
        RosterActor[] fineActors = NewActors();
        var coarse = new WarmupScene(coarseActors);
        var fine = new WarmupScene(fineActors);
        coarse.Begin(-170f);
        fine.Begin(-170f);

        coarse.Update(3.4f, -170f, 350f);
        for (int frame = 0; frame < 68; frame++)
            fine.Update(0.05f, -170f, 350f);

        for (int index = 0; index < coarseActors.Length; index++)
            Assert.InRange(Vector2.Distance(coarseActors[index].Player.Position,
                fineActors[index].Player.Position), 0f, 0.01f);
    }

    private static void AssertOnGrass(IReadOnlyList<RosterActor> actors)
    {
        float minimum = -170f + FieldPlayBounds.EndZoneInset;
        float maximum = 350f - FieldPlayBounds.EndZoneInset;
        Assert.All(actors, actor => Assert.InRange(actor.Player.Position.Y,
            minimum, maximum));
    }

    private static void AssertOverviewVisible(IReadOnlyList<RosterActor> actors)
    {
        var full = StadiumArtwork.PortraitDestination(704, 832, 1f);
        var overview = StadiumArtwork.PortraitDestination(704, 832, 0f);
        float scale = overview.Width / full.Width;
        foreach (RosterActor actor in actors)
        {
            Vector2 world = actor.Player.Position;
            Vector2 screen = new(overview.X + (world.X - full.X) * scale,
                overview.Y + (world.Y - full.Y) * scale);
            Assert.InRange(screen.X, 0f, 320f);
            Assert.InRange(screen.Y, 0f, 180f);
        }
    }

    private static RosterActor[] NewActors() => [.. Enum.GetValues<TeamId>()
        .SelectMany(team =>
        {
            TeamRoster roster = TeamRoster.Load(team);
            return roster.Players.Select(member => new RosterActor(roster, member,
                new PlayerEntity(null!, new PlayerSpawn(
                    RosterLayout.SidelinePosition(roster, member, -170f),
                    4, 0f, team))));
        })];
}
