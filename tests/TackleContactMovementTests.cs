using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class TackleContactMovementTests
{
    [Fact]
    public void ExistingTacklerMovesIntoPileOverTime()
    {
        PlayerEntity tackler = PlayerAt(90f, 100f, TeamId.Home);
        PlayerEntity carrier = PlayerAt(100f, 100f, TeamId.Away);
        var movement = new TackleContactMovement(tackler, carrier, 0.3f);

        Assert.Equal(new Vector2(90f, 100f), tackler.Position);
        movement.Update(0.1f, -170f, 350f);
        Assert.InRange(tackler.Position.X, 93f, 94f);
        Assert.False(movement.Complete);
        movement.Update(0.1f, -170f, 350f);
        Assert.InRange(tackler.Position.X, 96f, 97f);
        Assert.False(movement.Complete);
        movement.Update(0.1f, -170f, 350f);
        Assert.Equal(carrier.Position, tackler.Position);
        Assert.True(movement.Complete);
    }

    [Fact]
    public void ContactMovementEndsAtSamePositionAcrossUpdateSizes()
    {
        PlayerEntity carrier = PlayerAt(105f, 95f, TeamId.Away);
        PlayerEntity largeStepTackler = PlayerAt(96f, 104f, TeamId.Home);
        PlayerEntity smallStepTackler = PlayerAt(96f, 104f, TeamId.Home);
        var large = new TackleContactMovement(largeStepTackler, carrier, 0.3f);
        var small = new TackleContactMovement(smallStepTackler, carrier, 0.3f);

        large.Update(0.3f, -170f, 350f);
        for (int frame = 0; frame < 6; frame++)
            small.Update(0.05f, -170f, 350f);
        Assert.True(large.Complete);
        Assert.True(small.Complete);
        Assert.Equal(carrier.Position, largeStepTackler.Position);
        Assert.Equal(largeStepTackler.Position, smallStepTackler.Position);
    }

    private static PlayerEntity PlayerAt(float x, float y, TeamId team) =>
        new(null!, new PlayerSpawn(new Vector2(x, y), 0, 0f, team),
            PlayerAnimationKind.Run);
}
