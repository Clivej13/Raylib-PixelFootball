namespace RaylibPixelFootball.Game;

internal sealed class ScrimmageMatchup
{
    public ScrimmageMatchup(TeamId offenseTeam, TeamId playerTeam,
        ScrimmagePlay? playerChoice = null)
    {
        OffenseTeam = offenseTeam;
        DefenseTeam = offenseTeam == TeamId.Home ? TeamId.Away : TeamId.Home;
        PlayerTeam = playerTeam;
        OffenseFormation = TeamPlaybook.ForTeam(offenseTeam)
            .First(FormationSide.Offense);
        DefenseFormation = TeamPlaybook.ForTeam(DefenseTeam)
            .First(FormationSide.Defense);
        bool playerOnOffense = playerTeam == offenseTeam;
        OffensePlay = playerOnOffense
            ? playerChoice ?? OffenseFormation.Plays[0]
            : OffenseFormation.Plays[0];
        DefensePlay = playerOnOffense
            ? DefenseFormation.Plays[0]
            : playerChoice ?? DefenseFormation.Plays[0];
        if (!OffenseFormation.Plays.Contains(OffensePlay)
            || !DefenseFormation.Plays.Contains(DefensePlay))
            throw new ArgumentException("Selected play does not belong to this formation.");
    }

    public TeamId OffenseTeam { get; }
    public TeamId DefenseTeam { get; }
    public TeamId PlayerTeam { get; }
    public ScrimmageFormation OffenseFormation { get; }
    public ScrimmageFormation DefenseFormation { get; }
    public ScrimmagePlay OffensePlay { get; }
    public ScrimmagePlay DefensePlay { get; }
    public FormationSide PlayerSide =>
        PlayerTeam == OffenseTeam ? FormationSide.Offense : FormationSide.Defense;
    public ScrimmageFormation PlayerFormation =>
        PlayerSide == FormationSide.Offense ? OffenseFormation : DefenseFormation;
    public ScrimmagePlay PlayerPlay =>
        PlayerSide == FormationSide.Offense ? OffensePlay : DefensePlay;
}
