using System.Numerics;
using RaylibGameFramework.TwoD;

namespace RaylibPixelFootball.Game;

internal static class PlayerCollision
{
    // A circular footprint centred on the sprite's feet; diameter approximates shoulder width.
    public const float MinimumSeparation = 8f;

    public static Vector2 Move(Vector2 start, Vector2 displacement,
        IReadOnlyList<Vector2> obstacles, Vector2 minimum, Vector2 maximum) =>
        CircleCollision.Move(start, displacement, obstacles, minimum, maximum,
            MinimumSeparation);

    public static bool Clear(Vector2 position, IReadOnlyList<Vector2> obstacles) =>
        CircleCollision.Clear(position, obstacles, MinimumSeparation);
}
