using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class RosterWalkoffTests
{
    [Fact]
    public void CaptainsGatherThenReachMidfieldTogether()
    {
        var field = new FieldScene(40f);
        field.AttachSprites(null!);
        field.BeginWarmups();
        field.BeginFieldClear();
        for (int frame = 0; frame < 600 && !field.PregameFieldClearComplete; frame++)
            field.UpdateFieldClear(0.05f);
        Assert.True(field.PregameFieldClearComplete);

        for (int frame = 0; frame < 600 && !field.CaptainsGathered; frame++)
            field.UpdateCaptainGather(0.05f);
        Assert.True(field.CaptainsGathered);
        TeamId[] teams = [TeamId.Home, TeamId.Away];
        for (int teamIndex = 0; teamIndex < teams.Length; teamIndex++)
        for (int index = 0; index < 5; index++)
            Assert.InRange(Vector2.Distance(field.CaptainPositions[teamIndex * 5 + index],
                CoinTossLayout.CaptainGatherPosition(teams[teamIndex], index)), 0f, 2f);

        field.UpdateCaptainEntrance(CoinTossLayout.CaptainWalkSeconds / 2f);
        Assert.False(field.CaptainsArrived);
        field.UpdateCaptainEntrance(CoinTossLayout.CaptainWalkSeconds / 2f);
        Assert.True(field.CaptainsArrived);
        for (int teamIndex = 0; teamIndex < teams.Length; teamIndex++)
        for (int index = 0; index < 5; index++)
            Assert.Equal(CoinTossLayout.CaptainPosition(teams[teamIndex], index),
                field.CaptainPositions[teamIndex * 5 + index]);
    }

    [Fact]
    public void FullKickoffTeamsReachTheirOwnPositionGroups()
    {
        TeamRoster home = TeamRoster.Load(TeamId.Home);
        TeamRoster away = TeamRoster.Load(TeamId.Away);
        TeamRoster[] rosters = [home, away];
        var members = rosters.SelectMany(roster => roster.Players.Select(member =>
            (Roster: roster, Member: member,
                Player: new PlayerEntity(null!, new PlayerSpawn(
                    RosterLayout.SidelinePosition(roster, member, -170f),
                    0, 0f, roster.Team), PlayerAnimationKind.Run)))).ToArray();
        PlayerEntity[] field = [.. members
            .Where(entry => entry.Member.KickoffSlot >= 0)
            .OrderBy(entry => entry.Roster.Team)
            .ThenBy(entry => entry.Member.KickoffSlot)
            .Select(entry => entry.Player)];
        KickReturnPlay play = PlayCatalog.Current.DefaultPlay;
        for (int index = 0; index < field.Length; index++)
            field[index].Reset(play.Spawn(index), index < 11 ? 0 : 4);
        var byPlayer = members.ToDictionary(entry => entry.Player);
        var exits = new PostPlayExit();
        exits.Begin(field, [], [], -170f, 350f,
            player => RosterLayout.SidelinePosition(
                byPlayer[player].Roster, byPlayer[player].Member, -170f));
        for (int frame = 0; frame < 1600 && exits.RemainingCount > 0; frame++)
            exits.Update(0.05f, -170f, 350f, field);
        Assert.True(exits.RemainingCount == 0,
            string.Join("; ", field.Where(player => !exits.HasExited(player))
                .Select(player => $"{byPlayer[player].Member.Id}:{player.Position}")));
        Assert.All(field, player =>
            Assert.True(Vector2.Distance(player.Position,
                RosterLayout.SidelinePosition(byPlayer[player].Roster,
                    byPlayer[player].Member, -170f)) <= 2f));
    }
}
