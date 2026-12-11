using System.Numerics;
using RaylibGameFramework.TwoD;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class TwoDEngineTests
{
    [Fact]
    public void CollisionUsesTheRequestedSeparation()
    {
        Vector2 obstacle = new(10f, 0f);
        Vector2 minimum = new(-100f, -100f);
        Vector2 maximum = new(100f, 100f);
        Vector2 small = CircleCollision.Move(Vector2.Zero, new Vector2(20f, 0f),
            [obstacle], minimum, maximum, 4f);
        Vector2 large = CircleCollision.Move(Vector2.Zero, new Vector2(20f, 0f),
            [obstacle], minimum, maximum, 8f);

        Assert.InRange(small.X, 5.99f, 6.01f);
        Assert.InRange(large.X, 1.99f, 2.01f);
        Assert.True(CircleCollision.Clear(small, [obstacle], 4f));
        Assert.False(CircleCollision.Clear(small, [obstacle], 8f));
    }

    [Fact]
    public void SteeringUsesTheRequestedClearance()
    {
        Vector2 position = Vector2.Zero;
        Vector2 target = new(20f, 0f);
        Vector2 obstacle = new(8f, 0f);
        Vector2 waypoint = CircleSteering.AroundObstacles(position, target,
            [obstacle], 20f, 5f, 4f);

        Assert.Equal(new Vector2(12f, 5f), waypoint);
        Assert.Equal(target, CircleSteering.AroundObstacles(position, target,
            [obstacle], 5f, 5f, 4f));
    }
}
