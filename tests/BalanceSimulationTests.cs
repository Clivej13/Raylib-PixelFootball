using System.Numerics;
using RaylibPixelFootball.Game;
using Xunit;
using Xunit.Abstractions;

namespace RaylibPixelFootball.Tests;

// Seeded headless sampling keeps the first balance pass measurable and repeatable.
public sealed class BalanceSimulationTests
{
    private readonly ITestOutputHelper _output;

    public BalanceSimulationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void SampleKickoffBlockingAndCatching()
    {
        const int samples = 5000;
        var resolver = new ActionResolver(new SeededActionRandom(20261124));
        int sheds = 0, pancakes = 0, heldBlocks = 0, completed = 0, criticalDrops = 0;
        int[] exchanges = new int[Enum.GetValues<BlockExchangeOutcome>().Length];
        float blockSeconds = 0f, displacement = 0f, recovery = 0f;
        Vector2 defender = new(0f, 8f), blocker = Vector2.Zero, carrier = new(0f, -20f);

        for (int i = 0; i < samples; i++)
        {
            var contest = new BlockContest(5, 5, 5, 5, resolver);
            ActionResult? previous = null;
            while (contest.Outcome == BlockOutcome.Active)
            {
                contest.Update(0.05f, defender, blocker, carrier);
                if (contest.LastResult is { } result && !ReferenceEquals(previous, result))
                {
                    exchanges[(int)contest.LastExchange!.Value]++;
                    previous = result;
                }
            }
            blockSeconds += contest.Elapsed;
            displacement += contest.TotalDisplacementYards;
            if (contest.Outcome == BlockOutcome.DefenderPancakes) sheds++;
            if (contest.Outcome == BlockOutcome.BlockerPancakes) pancakes++;
            if (contest.Outcome == BlockOutcome.Released) heldBlocks++;
        }

        var catchHandler = new CatchHandler(resolver);
        var receiver = new PlayerAttributes(new Dictionary<PlayerAttribute, int>
            { [PlayerAttribute.Catching] = 7 });
        for (int i = 0; i < samples; i++)
        {
            var ball = new BallPossession();
            ball.BeginFlight(Vector2.Zero, BallPlayType.Kickoff);
            ActionResult result = catchHandler.Attempt(ball, receiver, default, 0, Vector2.Zero);
            if (ball.IsCarried)
            {
                completed++;
                recovery += ball.RecoveryRemaining;
            }
            if (result.Outcome == ActionOutcome.CriticalFailure) criticalDrops++;
        }

        float meanDuration = blockSeconds / samples;
        float shedRate = sheds / (float)samples;
        float pancakeRate = pancakes / (float)samples;
        float holdRate = heldBlocks / (float)samples;
        float meanDisplacement = displacement / samples;
        float completionRate = completed / (float)samples;
        float criticalDropRate = criticalDrops / (float)samples;
        float meanRecovery = recovery / Math.Max(1, completed);
        _output.WriteLine(
            $"engagement endings: duration={meanDuration:0.000}s defender pancake={shedRate:P2} blocker pancake={pancakeRate:P2} hold/release={holdRate:P2} displacement={meanDisplacement:+0.000;-0.000;0.000} yd");
        int checks = exchanges.Sum();
        _output.WriteLine(
            $"block checks: defender ground={exchanges[(int)BlockExchangeOutcome.DefenderGainsGround] / (float)checks:P2} defender pancake={exchanges[(int)BlockExchangeOutcome.DefenderPancakes] / (float)checks:P2} blocker ground={exchanges[(int)BlockExchangeOutcome.BlockerGainsGround] / (float)checks:P2} blocker pancake={exchanges[(int)BlockExchangeOutcome.BlockerPancakes] / (float)checks:P2} neutral={exchanges[(int)BlockExchangeOutcome.Neutral] / (float)checks:P2}");
        _output.WriteLine(
            $"routine catches: completion={completionRate:P2} critical drop={criticalDropRate:P2} recovery={meanRecovery:0.000}s");

        Assert.InRange(meanDuration, 1.0f, 1.25f);
        Assert.InRange(shedRate, 0.08f, 0.16f);
        Assert.InRange(pancakeRate, 0.02f, 0.10f);
        Assert.InRange(holdRate, 0.75f, 0.9f);
        Assert.True(shedRate > pancakeRate);
        Assert.All(exchanges, count => Assert.True(count > 0));
        Assert.True(exchanges[(int)BlockExchangeOutcome.Neutral] > checks / 2);
        Assert.InRange(completionRate, 0.95f, 1f);
        Assert.InRange(criticalDropRate, 0f, 0.01f);
    }
}
