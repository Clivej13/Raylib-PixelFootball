namespace RaylibPixelFootball.Game;

internal sealed class RecoveryWeights
{
    public required RecoveryTimingFile Tackled { get; init; }
    public required RecoveryTimingFile MadeTackle { get; init; }
    public required RecoveryTimingFile MissedTackle { get; init; }
    public required RecoveryTimingFile LostBlock { get; init; }
    public required RecoveryTimingFile LostPassRush { get; init; }
    public required RecoveryTimingFile PostPlayCollision { get; init; }

    public RecoveryTimingFile For(DownEvent cause) => cause switch
    {
        DownEvent.Tackled => Tackled,
        DownEvent.MadeTackle => MadeTackle,
        DownEvent.MissedTackle => MissedTackle,
        DownEvent.LostBlock => LostBlock,
        DownEvent.LostPassRush => LostPassRush,
        DownEvent.PostPlayCollision => PostPlayCollision,
        _ => throw new ArgumentOutOfRangeException(nameof(cause))
    };

    public void Validate()
    {
        foreach (DownEvent cause in Enum.GetValues<DownEvent>())
            For(cause).Validate(cause.ToString());
    }
}

internal sealed class RecoveryTimingFile
{
    public required float MinimumDownSeconds { get; init; }
    public required float GetUpPlaybackRate { get; init; }

    public void Validate(string cause)
    {
        if (!float.IsFinite(MinimumDownSeconds) || MinimumDownSeconds < 0f
            || !float.IsFinite(GetUpPlaybackRate) || GetUpPlaybackRate <= 0f)
            throw new InvalidDataException($"Invalid recovery weights for {cause}.");
    }
}

internal sealed class BallBehaviorWeights
{
    public required int MaximumCatchAttempts { get; init; }
    public required float Gravity { get; init; }
    public required float DeflectedVelocityX { get; init; }
    public required float DeflectedVelocityY { get; init; }
    public required float DroppedVelocityY { get; init; }
    public required float CatchRetryCooldownSeconds { get; init; }
    public required float BobbleWindowSeconds { get; init; }
    public required float CarriedOffsetX { get; init; }
    public required float CarriedOffsetY { get; init; }

    public void Validate()
    {
        if (MaximumCatchAttempts < 1 || !float.IsFinite(Gravity) || Gravity < 0f
            || !float.IsFinite(DeflectedVelocityX) || !float.IsFinite(DeflectedVelocityY)
            || !float.IsFinite(DroppedVelocityY)
            || !float.IsFinite(CatchRetryCooldownSeconds) || CatchRetryCooldownSeconds < 0f
            || !float.IsFinite(BobbleWindowSeconds) || BobbleWindowSeconds < 0f
            || !float.IsFinite(CarriedOffsetX) || !float.IsFinite(CarriedOffsetY))
            throw new InvalidDataException("Invalid BallBehavior weights.");
    }
}

internal sealed class EngagementTimingWeights
{
    public required float WinnerRecoverySeconds { get; init; }
    public required float LoserMinimumRecoverySeconds { get; init; }
    public required float WinnerReengageSeconds { get; init; }
    public required float LoserReengageDelaySeconds { get; init; }
    public required float ReleasedReengageSeconds { get; init; }
    public required float TackleRetrySeconds { get; init; }

    public void Validate()
    {
        foreach (float seconds in new[] { WinnerRecoverySeconds,
            LoserMinimumRecoverySeconds, WinnerReengageSeconds,
            LoserReengageDelaySeconds, ReleasedReengageSeconds, TackleRetrySeconds })
            if (!float.IsFinite(seconds) || seconds < 0f)
                throw new InvalidDataException("Invalid EngagementTiming weights.");
    }
}

internal sealed class PostPlayExitWeights
{
    public required float StallSeconds { get; init; }
    public required float MinimumProgress { get; init; }
    public required float ContactMargin { get; init; }
    public required float YieldDownSeconds { get; init; }

    public void Validate()
    {
        if (!float.IsFinite(StallSeconds) || StallSeconds <= 0f
            || !float.IsFinite(MinimumProgress) || MinimumProgress <= 0f
            || !float.IsFinite(ContactMargin) || ContactMargin < 0f
            || !float.IsFinite(YieldDownSeconds) || YieldDownSeconds < 0f)
            throw new InvalidDataException("Invalid post-play exit weights.");
    }
}

internal sealed class KickoffWeights
{
    public required float WindupSeconds { get; init; }
    public required float FlightSeconds { get; init; }
    public required float CatchRadius { get; init; }
    public required float BounceCatchRadius { get; init; }
    public required float ArcHeight { get; init; }
    public required float SpiralFrameSeconds { get; init; }
    public required float LooseBallTimeoutSeconds { get; init; }
    public required int LandingSpreadX { get; init; }
    public required int AimLaneOffset { get; init; }
    public required int MinimumTargetYards { get; init; }
    public required int MaximumTargetYards { get; init; }
    public required int MinimumShortTargetYards { get; init; }
    public required int MaximumShortTargetYards { get; init; }
    public required int ShortKickChancePercent { get; init; }
    public required int TouchbackReturnThreshold { get; init; }
    public required int TouchbackChancePercent { get; init; }
    public required int TouchbackOvershootYards { get; init; }
    public required int LandingSpreadY { get; init; }
    public required float LandingMarkerStartSize { get; init; }
    public required float LandingMarkerEndSize { get; init; }
    public required int BounceSpreadX { get; init; }
    public required int BounceSpreadY { get; init; }
    public required float BounceArcHeight { get; init; }
    public required int BounceCount { get; init; }
    public required float BounceDecay { get; init; }
    public required float[] BounceFrameSeconds { get; init; }

    public void Validate()
    {
        if (!float.IsFinite(WindupSeconds) || WindupSeconds <= 0f
            || !float.IsFinite(FlightSeconds) || FlightSeconds <= 0f
            || !float.IsFinite(CatchRadius) || CatchRadius <= 0f
            || !float.IsFinite(BounceCatchRadius) || BounceCatchRadius <= 0f
            || BounceCatchRadius > CatchRadius
            || !float.IsFinite(ArcHeight) || ArcHeight < 0f
            || !float.IsFinite(SpiralFrameSeconds) || SpiralFrameSeconds <= 0f
            || !float.IsFinite(LooseBallTimeoutSeconds) || LooseBallTimeoutSeconds <= 0f
            || LandingSpreadX < 0 || AimLaneOffset <= LandingSpreadX
            || MinimumTargetYards <= 0 || MaximumTargetYards < MinimumTargetYards
            || MinimumShortTargetYards <= 0
            || MaximumShortTargetYards < MinimumShortTargetYards
            || MaximumShortTargetYards >= MinimumTargetYards
            || ShortKickChancePercent is < 0 or > 100
            || TouchbackReturnThreshold is < 1 or > 10
            || TouchbackChancePercent is < 0 or > 100
            || TouchbackOvershootYards <= 0
            || LandingSpreadY < 0
            || !float.IsFinite(LandingMarkerStartSize) || LandingMarkerStartSize <= 0f
            || !float.IsFinite(LandingMarkerEndSize) || LandingMarkerEndSize <= 0f
            || LandingMarkerEndSize > LandingMarkerStartSize
            || BounceSpreadX < 0 || BounceSpreadY < 0
            || !float.IsFinite(BounceArcHeight) || BounceArcHeight < 0f
            || BounceCount < 1 || !float.IsFinite(BounceDecay)
            || BounceDecay is <= 0f or > 1f
            || BounceFrameSeconds.Length != 8
            || BounceFrameSeconds.Any(value => !float.IsFinite(value) || value <= 0f))
            throw new InvalidDataException("Invalid Kickoff weights.");
    }
}

internal sealed class PlayerRatingWeights
{
    public required int DefaultRating { get; init; }
    public required int DefaultReturnRating { get; init; }
    public required RatingPattern CoverageBlockShedding { get; init; }
    public required RatingPattern CoverageStrength { get; init; }
    public required RatingPattern CoverageStripBall { get; init; }
    public required RatingPattern ReturnBlocking { get; init; }
    public required RatingPattern ReturnStrength { get; init; }
    public required RatingPattern ReturnCatching { get; init; }
    public required RatingPattern ReturnBallSecurity { get; init; }

    public void Validate()
    {
        if (DefaultRating is < 1 or > 10 || DefaultReturnRating is < 1 or > 10)
            throw new InvalidDataException("Invalid default player rating.");
        foreach (RatingPattern pattern in new[] { CoverageBlockShedding,
            CoverageStrength, CoverageStripBall, ReturnBlocking, ReturnStrength,
            ReturnCatching, ReturnBallSecurity })
            pattern.Validate();
    }
}

internal sealed class RatingPattern
{
    public required int Base { get; init; }
    public required int Step { get; init; }
    public required int Modulo { get; init; }

    public int At(int index) => Base + index * Step % Modulo;

    public void Validate()
    {
        if (Modulo <= 0 || Step < 0
            || Enumerable.Range(0, 11).Any(index => At(index) is < 1 or > 10))
            throw new InvalidDataException("Invalid kickoff player rating pattern.");
    }
}
