using System.Numerics;
using RaylibGameFramework.TwoD;

namespace RaylibPixelFootball.Game;

internal static class PlayerSteering
{
    public const float LookAhead = 30f;
    public const float DetourClearance = PlayerCollision.MinimumSeparation + 3f;

    public static Vector2 AroundPlayers(Vector2 position, Vector2 target,
        IReadOnlyList<Vector2> obstacles, float preferredSide = 1f,
        float minimumAhead = -PlayerCollision.MinimumSeparation) =>
        CircleSteering.AroundObstacles(position, target, obstacles,
            LookAhead, DetourClearance, PlayerCollision.MinimumSeparation,
            preferredSide, minimumAhead);

    public static Vector2 AroundBlockers(Vector2 position, Vector2 target,
        IReadOnlyList<PlayerEntity> blockers) =>
        AroundPlayers(position, target, blockers
            .Where(blocker => blocker.BlocksMovement && !blocker.HasBall)
            .Select(blocker => blocker.Position).ToArray(), -1f, 0.0001f);
}
