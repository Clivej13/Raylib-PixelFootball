namespace RaylibPixelFootball.Game;

internal readonly record struct KickIntent(KickAim Lane, int DistanceYards, bool Touchback);

// The CPU chooses an intentional lane and distance; the kick applies accuracy error later.
internal sealed class CpuKickPlanner
{
    private readonly IActionRandom _random;

    public CpuKickPlanner(IActionRandom random) => _random = random;

    public KickIntent Choose(int returnRating)
    {
        if (returnRating is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(returnRating));

        KickoffWeights weights = ActionProfiles.Weights.Kickoff;
        if (returnRating >= weights.TouchbackReturnThreshold
            && RollPercent() <= weights.TouchbackChancePercent)
            return new KickIntent(KickAim.Center, 0, Touchback: true);

        int lane = _random.NextInclusive((int)KickAim.Left, (int)KickAim.Right);
        bool shortKick = RollPercent() <= weights.ShortKickChancePercent;
        int minimum = shortKick ? weights.MinimumShortTargetYards : weights.MinimumTargetYards;
        int maximum = shortKick ? weights.MaximumShortTargetYards : weights.MaximumTargetYards;
        int distance = _random.NextInclusive(minimum, maximum);
        if (lane is < (int)KickAim.Left or > (int)KickAim.Right
            || distance < minimum || distance > maximum)
            throw new InvalidOperationException("CPU kick RNG returned an out-of-range target.");
        return new KickIntent((KickAim)lane, distance, Touchback: false);
    }

    private int RollPercent()
    {
        int roll = _random.NextInclusive(1, 100);
        if (roll is < 1 or > 100)
            throw new InvalidOperationException("CPU kick RNG returned an out-of-range percentage.");
        return roll;
    }
}
