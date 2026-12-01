using System.Numerics;

namespace RaylibPixelFootball.Game;

internal static class FieldPlayBounds
{
    public const float LeftSideline = 48f;
    public const float RightSideline = 272f;
    // The artwork includes a margin beyond each ten-yard end zone.
    public const float EndZoneInset = 20f + 10f * PlayerEntity.WorldUnitsPerYard;

    public static int ScoringDirection(TeamId team) => team == TeamId.Away ? 1 : -1;

    public static Vector2 ScoringTarget(Vector2 position, TeamId team,
        float fieldTop, float fieldBottom) => new(position.X,
            ScoringDirection(team) > 0 ? fieldBottom - EndZoneInset
                : fieldTop + EndZoneInset);

    public static KickoffEndReason CheckCarrier(Vector2 feet, float fieldTop, float fieldBottom)
    {
        if (feet.X <= LeftSideline || feet.X >= RightSideline)
            return KickoffEndReason.OutOfBounds;
        if (feet.Y <= fieldTop + EndZoneInset || feet.Y >= fieldBottom - EndZoneInset)
            return KickoffEndReason.EndZone;
        return KickoffEndReason.None;
    }

    public static KickoffEndReason CheckCarrier(Vector2 feet, TeamId team,
        float fieldTop, float fieldBottom)
    {
        if (feet.X <= LeftSideline || feet.X >= RightSideline)
            return KickoffEndReason.OutOfBounds;
        bool atTop = feet.Y <= fieldTop + EndZoneInset;
        bool atBottom = feet.Y >= fieldBottom - EndZoneInset;
        if (!atTop && !atBottom) return KickoffEndReason.None;
        return (atBottom && ScoringDirection(team) > 0)
            || (atTop && ScoringDirection(team) < 0)
            ? KickoffEndReason.EndZone : KickoffEndReason.Safety;
    }
}
