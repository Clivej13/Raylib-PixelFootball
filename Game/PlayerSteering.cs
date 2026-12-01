using System.Numerics;

namespace RaylibPixelFootball.Game;

internal static class PlayerSteering
{
    public const float LookAhead = 30f;
    public const float DetourClearance = PlayerCollision.MinimumSeparation + 3f;

    // Shared local waypoint steering for coverage and post-play exits.
    public static Vector2 AroundPlayers(Vector2 position, Vector2 target,
        IReadOnlyList<Vector2> obstacles, float preferredSide = 1f,
        float minimumAhead = -PlayerCollision.MinimumSeparation)
    {
        Vector2 route = target - position;
        if (route.LengthSquared() < 0.0001f) return target;
        Vector2 forward = Vector2.Normalize(route);
        Vector2 lateral = new(-forward.Y, forward.X);
        Vector2? nearest = null;
        float nearestForward = float.MaxValue;
        float nearestSide = 0f;
        foreach (Vector2 obstacle in obstacles)
        {
            Vector2 offset = obstacle - position;
            float ahead = Vector2.Dot(offset, forward);
            float side = Vector2.Dot(offset, lateral);
            if (ahead < minimumAhead || ahead >= LookAhead
                || MathF.Abs(side) >= DetourClearance || ahead >= nearestForward)
                continue;
            nearest = obstacle;
            nearestForward = ahead;
            nearestSide = side;
        }
        if (nearest is null) return target;
        float direction = MathF.Abs(nearestSide) > 0.5f
            ? (nearestSide > 0f ? -1f : 1f)
            : MathF.Sign(preferredSide);
        return nearest.Value
            + lateral * direction * DetourClearance
            + forward * PlayerCollision.MinimumSeparation;
    }

    public static Vector2 AroundBlockers(Vector2 position, Vector2 target,
        IReadOnlyList<PlayerEntity> blockers) =>
        AroundPlayers(position, target, blockers
            .Where(blocker => blocker.BlocksMovement && !blocker.HasBall)
            .Select(blocker => blocker.Position).ToArray(), -1f, 0.0001f);
}
