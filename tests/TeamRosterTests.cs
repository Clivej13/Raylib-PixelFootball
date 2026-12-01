using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class TeamRosterTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EachTeamHasFiftyThreePlayersFortyEightActiveAndElevenOnField(
        int teamValue)
    {
        TeamId team = (TeamId)teamValue;
        TeamRoster roster = TeamRoster.Load(team);
        Assert.Equal(53, roster.Players.Length);
        Assert.Equal(48, roster.ActiveCount);
        Assert.Equal(5, roster.Players.Count(player => !player.GameDayActive));
        Assert.Equal(11, roster.KickoffLineup.Count);
        Assert.Equal(42, roster.Sideline.Count);
        Assert.All(roster.KickoffLineup, player => Assert.True(player.GameDayActive));
        Assert.True(roster.Players.Count(player => player.Position == RosterPosition.OL
            && player.GameDayActive) >= 8);
        Assert.All(roster.Players.Where(player => player.Starter),
            player => Assert.True(player.GameDayActive));
        Assert.Equal(53, roster.Players.Select(player => player.Id).Distinct().Count());
    }

    [Fact]
    public void KickoffLineupsUseRealRosterPlayersAndPlaceKickerAndReturner()
    {
        TeamRoster home = TeamRoster.Load(TeamId.Home);
        TeamRoster away = TeamRoster.Load(TeamId.Away);
        Assert.Equal(RosterPosition.K, home.KickoffLineup[5].Position);
        Assert.Equal(RosterPosition.WR, away.KickoffLineup[5].Position);
        Assert.Equal(RosterPosition.WR, away.KickoffLineup[6].Position);
        Assert.Equal(84, home.Sideline.Count + away.Sideline.Count);
    }

    [Fact]
    public void SidelineGroupsRemainDistinctAndAtTheirOwnTeamSide()
    {
        foreach (TeamId team in Enum.GetValues<TeamId>())
        {
            TeamRoster roster = TeamRoster.Load(team);
            Vector2[] positions = roster.Players.Select(member =>
                RosterLayout.SidelinePosition(roster, member, -170f)).ToArray();
            Assert.Equal(53, positions.Distinct().Count());
            Assert.All(positions, position =>
            {
                Assert.True(team == TeamId.Home
                    ? position.X < FieldPlayBounds.LeftSideline
                    : position.X > FieldPlayBounds.RightSideline);
                Assert.InRange(position.Y, -70f, 250f);
            });
            for (int first = 0; first < positions.Length; first++)
            for (int second = first + 1; second < positions.Length; second++)
                Assert.True(Vector2.Distance(positions[first], positions[second])
                    >= PlayerEntity.DisplaySize - 0.01f);
            Assert.True(roster.Players.Where(member => member.Position == RosterPosition.WR)
                .Select(member => RosterLayout.SidelinePosition(roster, member, -170f).Y)
                .Max() <
                roster.Players.Where(member => member.Position == RosterPosition.OL)
                .Select(member => RosterLayout.SidelinePosition(roster, member, -170f).Y)
                .Min());
        }
    }

    [Fact]
    public void CoachesStandInsideTheirGroupsWithoutOverlappingPlayers()
    {
        foreach (TeamId team in Enum.GetValues<TeamId>())
        {
            TeamRoster roster = TeamRoster.Load(team);
            Vector2[] players = roster.Players.Select(member =>
                RosterLayout.SidelinePosition(roster, member, -170f)).ToArray();
            Vector2[] coaches = Enumerable.Range(-1, RosterLayout.GroupCount + 1)
                .Select(group => RosterLayout.CoachSidelinePosition(
                    roster, group, -170f)).ToArray();
            Vector2[] everyone = [.. players, .. coaches];
            Assert.Equal(63, everyone.Distinct().Count());
            Assert.All(everyone, position => Assert.InRange(position.Y,
                -70f, 250f));
            for (int first = 0; first < everyone.Length; first++)
            for (int second = first + 1; second < everyone.Length; second++)
                Assert.True(Vector2.Distance(everyone[first], everyone[second])
                    >= PlayerEntity.DisplaySize - 0.01f);

            for (int group = 0; group < RosterLayout.GroupCount; group++)
            {
                Vector2[] groupPlayers = roster.Players
                    .Where(member => member.GroupIndex == group)
                    .Select(member => RosterLayout.SidelinePosition(
                        roster, member, -170f)).ToArray();
                Assert.InRange(coaches[group + 1].Y,
                    groupPlayers.Min(position => position.Y),
                    groupPlayers.Max(position => position.Y));
            }
            float offenseEnd = roster.Players
                .Where(member => member.GroupIndex == 4)
                .Max(member => RosterLayout.SidelinePosition(
                    roster, member, -170f).Y);
            float defenseStart = roster.Players
                .Where(member => member.GroupIndex == 5)
                .Min(member => RosterLayout.SidelinePosition(
                    roster, member, -170f).Y);
            Assert.InRange(coaches[0].Y, offenseEnd, defenseStart);
        }
    }

    [Fact]
    public void CoachesCoverEveryPositionGroupAndReturnToPlayCalling()
    {
        TeamRoster home = TeamRoster.Load(TeamId.Home);
        TeamRoster away = TeamRoster.Load(TeamId.Away);
        var crew = new CoachCrew();
        crew.ConfigureRosters(home, away);
        crew.TakeSidelines(-170f);
        Assert.Equal(20, crew.Coaches.Count);
        Assert.Equal(10, crew.Coaches.Count(coach => coach.Team == TeamId.Home));
        Assert.All(crew.Coaches, coach =>
            Assert.True(coach.Position.X < 48f || coach.Position.X > 272f));
        crew.BeginWarmups(-170f);
        Assert.All(crew.Coaches, coach =>
        {
            TeamRoster roster = coach.Team == TeamId.Home ? home : away;
            Vector2 sideline = RosterLayout.CoachSidelinePosition(roster,
                coach.GroupIndex, -170f);
            Assert.Equal(sideline, coach.Position);
            Assert.True(coach.Position.X < FieldPlayBounds.LeftSideline
                || coach.Position.X > FieldPlayBounds.RightSideline);
            Assert.Equal(coach.Team == TeamId.Home ? 0 : 4, coach.Direction);
        });
        crew.BeginClear();
        crew.Clear(0.75f);
        Assert.True(crew.ClearComplete);
        Assert.All(crew.Coaches, coach =>
        {
            TeamRoster roster = coach.Team == TeamId.Home ? home : away;
            Vector2 destination = RosterLayout.CoachSidelinePosition(roster,
                coach.GroupIndex, -170f);
            Assert.InRange(Vector2.Distance(coach.Position, destination), 0f, 0.01f);
            Assert.Equal(coach.Team == TeamId.Home ? 2 : 6, coach.Direction);
        });
        crew.TakeSidelines(-170f);
        Assert.All(crew.Coaches, coach =>
            Assert.Equal(coach.Team == TeamId.Home ? 2 : 6, coach.Direction));
        crew.React(TeamId.Home, CoachAnimation.Celebrate);
        Assert.All(crew.Coaches.Where(coach => coach.Team == TeamId.Home),
            coach => Assert.Equal(CoachAnimation.Celebrate, coach.Animation));
        crew.Update(1f);
        Assert.All(crew.Coaches, coach =>
            Assert.Equal(CoachAnimation.PlayCall, coach.Animation));
    }
}
