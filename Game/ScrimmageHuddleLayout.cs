using System.Numerics;

namespace RaylibPixelFootball.Game;

internal static class ScrimmageHuddleLayout
{
    public const float HoldSeconds = 1f;
    public const float ReceiverReleaseDistance = 12f;

    public static Vector2 Offense(Vector2 spot, int direction,
        int ringIndex, int ringCount, float fieldTop, float fieldBottom) =>
        Ring(new Vector2(spot.X, Math.Clamp(spot.Y - direction * 30f,
                fieldTop + 22f, fieldBottom - 22f)),
            22f, ringIndex, ringCount);

    public static Vector2 Defense(Vector2 spot, int direction,
        int ringIndex, int ringCount, float fieldTop, float fieldBottom) =>
        Ring(new Vector2(spot.X, Math.Clamp(spot.Y + direction * 30f,
                fieldTop + 20f, fieldBottom - 20f)),
            20f, ringIndex, ringCount);

    public static Vector2 CornerWait(Vector2 spot, int direction,
        float receiverLateralYards, float fieldTop, float fieldBottom) =>
        new(spot.X + receiverLateralYards * PlayerEntity.WorldUnitsPerYard,
            Math.Clamp(spot.Y + direction * 19f,
                fieldTop + 12f, fieldBottom - 12f));

    public static bool ReceiverHasBroken(Vector2 receiver,
        Vector2 huddlePosition) =>
        Vector2.DistanceSquared(receiver, huddlePosition)
            >= ReceiverReleaseDistance * ReceiverReleaseDistance;

    private static Vector2 Ring(Vector2 center, float radius,
        int index, int count)
    {
        if (index < -1 || count <= 0 || index >= count)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (index == -1) return center;
        float angle = (index + 0.5f) * 2f * MathF.PI / count;
        return center + new Vector2(MathF.Sin(angle), MathF.Cos(angle))
            * radius;
    }
}
