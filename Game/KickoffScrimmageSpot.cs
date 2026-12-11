using System.Numerics;

namespace RaylibPixelFootball.Game;

internal readonly record struct ScrimmageSpot(TeamId Possession, Vector2 Position);

internal static class KickoffScrimmageSpot
{
    public const float TouchbackYards = 35f;
    public const float OutOfBoundsKickYards = 40f;

    public static ScrimmageSpot? Resolve(KickoffEndReason reason,
        TeamId? carrierTeam, Vector2 deadBall, float fieldTop, float fieldBottom)
    {
        TeamId possession = reason switch
        {
            KickoffEndReason.Touchback or KickoffEndReason.KickOutOfBounds =>
                TeamId.Away,
            KickoffEndReason.Tackled or KickoffEndReason.OutOfBounds
                when carrierTeam is not null => carrierTeam.Value,
            _ => default
        };
        if (reason is not (KickoffEndReason.Touchback
                or KickoffEndReason.KickOutOfBounds
                or KickoffEndReason.Tackled or KickoffEndReason.OutOfBounds))
            return null;
        if (carrierTeam is null
            && reason is (KickoffEndReason.Tackled or KickoffEndReason.OutOfBounds))
            return null;

        float topGoal = fieldTop + FieldPlayBounds.EndZoneInset;
        float bottomGoal = fieldBottom - FieldPlayBounds.EndZoneInset;
        float y = reason switch
        {
            KickoffEndReason.Touchback =>
                OwnGoal(possession, topGoal, bottomGoal)
                + FieldPlayBounds.ScoringDirection(possession)
                    * TouchbackYards * PlayerEntity.WorldUnitsPerYard,
            KickoffEndReason.KickOutOfBounds =>
                OwnGoal(possession, topGoal, bottomGoal)
                + FieldPlayBounds.ScoringDirection(possession)
                    * OutOfBoundsKickYards * PlayerEntity.WorldUnitsPerYard,
            _ => deadBall.Y
        };
        return new ScrimmageSpot(possession,
            new Vector2(160f, Math.Clamp(y, topGoal + 2f, bottomGoal - 2f)));
    }

    private static float OwnGoal(TeamId team, float topGoal, float bottomGoal) =>
        team == TeamId.Away ? topGoal : bottomGoal;
}
