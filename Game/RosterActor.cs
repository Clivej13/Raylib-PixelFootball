using System.Numerics;

namespace RaylibPixelFootball.Game;

internal sealed record RosterActor(TeamRoster Roster, RosterMember Member,
    PlayerEntity Player)
{
    public Vector2 SidelinePosition(float fieldTop) =>
        RosterLayout.SidelinePosition(Roster, Member, fieldTop);
    public Vector2 WarmupPosition(float fieldTop) =>
        RosterLayout.WarmupPosition(Roster, Member, fieldTop);
}
