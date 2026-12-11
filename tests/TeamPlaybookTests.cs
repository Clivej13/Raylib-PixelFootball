using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class TeamPlaybookTests
{
    [Fact]
    public void BothTeamsUseTheSameFormationsAndPlays()
    {
        TeamPlaybook home = TeamPlaybook.ForTeam(TeamId.Home);
        TeamPlaybook away = TeamPlaybook.ForTeam(TeamId.Away);
        Assert.NotSame(home, away);
        Assert.Equal(home.Id, away.Id);
        Assert.Equal(home.Formations.Select(formation => formation.Id),
            away.Formations.Select(formation => formation.Id));
        foreach (ScrimmageFormation formation in home.Formations)
            Assert.Equal(formation.Plays.Select(play => play.Id),
                away.Formation(formation.Id).Plays.Select(play => play.Id));
    }

    [Fact]
    public void AceIsBalancedTwelvePersonnelWithAnAGapRun()
    {
        ScrimmageFormation ace = TeamPlaybook.ForTeam(TeamId.Home)
            .Formation("ace-12");
        Assert.Equal(FormationSide.Offense, ace.Side);
        Assert.Equal("12", ace.Personnel);
        Assert.Equal(1, ace.Slots.Count(slot => slot.Position == RosterPosition.QB));
        Assert.Equal(1, ace.Slots.Count(slot => slot.Position == RosterPosition.RB));
        Assert.Equal(2, ace.Slots.Count(slot => slot.Position == RosterPosition.TE));
        Assert.Equal(2, ace.Slots.Count(slot => slot.Position == RosterPosition.WR));
        Assert.Equal(5, ace.Slots.Count(slot => slot.Position == RosterPosition.OL));
        Assert.Equal(-ace.Slot("TE-L").LateralYards,
            ace.Slot("TE-R").LateralYards);
        Assert.Equal(-ace.Slot("WR-L").LateralYards,
            ace.Slot("WR-R").LateralYards);

        ScrimmagePlay run = ace.Play("ace-a-gap");
        Assert.Equal(ScrimmagePlayKind.Run, run.Kind);
        Assert.Equal("RB", run.BallCarrierSlot);
        Assert.Equal(ScrimmageAction.Handoff, run.Assignment("QB").Action);
        Assert.Equal(ScrimmageAction.RunGap, run.Assignment("RB").Action);
    }

    [Fact]
    public void FourThreeCoverTwoManHasFourRushersAndTwoDeepSafeties()
    {
        ScrimmageFormation defense = TeamPlaybook.ForTeam(TeamId.Away)
            .Formation("base-4-3");
        Assert.Equal(FormationSide.Defense, defense.Side);
        Assert.Equal(4, defense.Slots.Count(slot => slot.Position == RosterPosition.DL));
        Assert.Equal(3, defense.Slots.Count(slot => slot.Position == RosterPosition.LB));
        Assert.Equal(2, defense.Slots.Count(slot => slot.Position == RosterPosition.CB));
        Assert.Equal(2, defense.Slots.Count(slot => slot.Position == RosterPosition.S));

        ScrimmagePlay cover = defense.Play("cover-2-man");
        Assert.Equal(4, cover.Assignments.Count(assignment =>
            assignment.Action == ScrimmageAction.Rush));
        Assert.Equal(5, cover.Assignments.Count(assignment =>
            assignment.Action == ScrimmageAction.Man));
        Assert.Equal(2, cover.Assignments.Count(assignment =>
            assignment.Action == ScrimmageAction.DeepHalf));
        Assert.Equal("WR-L", cover.Assignment("CB-L").TargetSlot);
        Assert.Equal("WR-R", cover.Assignment("CB-R").TargetSlot);
    }

    [Fact]
    public void EveryFormationSlotHasAnActiveRosterPlayerOnBothTeams()
    {
        foreach (TeamId team in Enum.GetValues<TeamId>())
        {
            TeamRoster roster = TeamRoster.Load(team);
            TeamPlaybook book = TeamPlaybook.ForTeam(team);
            foreach (ScrimmageFormation formation in book.Formations)
                foreach (FormationSlot slot in formation.Slots)
                    Assert.Contains(roster.Players, member =>
                        member.GameDayActive
                        && member.Position == slot.Position
                        && member.Depth == slot.Depth);
        }
    }
}
