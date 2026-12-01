using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal enum PregameStage
{
    Skyline,
    Stadium,
    FieldZoom,
    Warmups,
    FieldClear,
    CaptainGather,
    CaptainWalk,
    CoinZoom,
    Complete
}

internal sealed class PregameSequence
{
    public const float SkylineSeconds = 2f;
    public const float StadiumSeconds = 2f;
    public const float FieldZoomSeconds = 2f;
    public const float WarmupSeconds = 8f;
    public const float FieldClearSeconds = 1.5f;
    public const float CaptainGatherSeconds = 1f;
    public const float CaptainWalkSeconds = CoinTossLayout.CaptainWalkSeconds;
    public const float CoinZoomSeconds = 1.2f;
    public const float TotalSeconds = SkylineSeconds + StadiumSeconds
        + FieldZoomSeconds + WarmupSeconds + FieldClearSeconds
        + CaptainGatherSeconds + CaptainWalkSeconds + CoinZoomSeconds;

    private const float WarmupStart = SkylineSeconds + StadiumSeconds
        + FieldZoomSeconds;
    private const float ClearStart = WarmupStart + WarmupSeconds;
    private const float GatherStart = ClearStart + FieldClearSeconds;
    private const float CaptainStart = GatherStart + CaptainGatherSeconds;
    private const float CoinZoomStart = CaptainStart + CaptainWalkSeconds;

    public float Elapsed { get; private set; }
    public bool IsComplete => Elapsed >= TotalSeconds;

    public PregameStage Stage => Elapsed switch
    {
        < SkylineSeconds => PregameStage.Skyline,
        < SkylineSeconds + StadiumSeconds => PregameStage.Stadium,
        < WarmupStart => PregameStage.FieldZoom,
        < ClearStart => PregameStage.Warmups,
        < GatherStart => PregameStage.FieldClear,
        < CaptainStart => PregameStage.CaptainGather,
        < CoinZoomStart => PregameStage.CaptainWalk,
        < TotalSeconds => PregameStage.CoinZoom,
        _ => PregameStage.Complete
    };

    public float StageProgress => Stage switch
    {
        PregameStage.Skyline => Elapsed / SkylineSeconds,
        PregameStage.Stadium => (Elapsed - SkylineSeconds) / StadiumSeconds,
        PregameStage.FieldZoom => (Elapsed - SkylineSeconds - StadiumSeconds)
            / FieldZoomSeconds,
        PregameStage.Warmups => (Elapsed - WarmupStart) / WarmupSeconds,
        PregameStage.FieldClear => (Elapsed - ClearStart) / FieldClearSeconds,
        PregameStage.CaptainGather => (Elapsed - GatherStart) / CaptainGatherSeconds,
        PregameStage.CaptainWalk => (Elapsed - CaptainStart) / CaptainWalkSeconds,
        PregameStage.CoinZoom => (Elapsed - CoinZoomStart) / CoinZoomSeconds,
        _ => 1f
    };

    // The camera pulls out during warmups, then pushes in once only the captains remain.
    public float PortraitZoom => Stage switch
    {
        PregameStage.FieldZoom => Smooth(StageProgress),
        PregameStage.Warmups => 1f - Smooth(Math.Clamp(
            (Elapsed - WarmupStart) / 1.2f, 0f, 1f)),
        PregameStage.FieldClear or PregameStage.CaptainGather
            or PregameStage.CaptainWalk => 0f,
        PregameStage.CoinZoom => Smooth(StageProgress),
        PregameStage.Complete => 1f,
        _ => 0f
    };

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    public void Reset() => Elapsed = 0;

    public void Skip() => Elapsed = TotalSeconds;

    public void Update(float deltaTime, bool fieldClearComplete = true,
        bool captainsGathered = true, bool captainsArrived = true)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        float next = Math.Min(TotalSeconds, Elapsed + deltaTime);
        if (!fieldClearComplete && Elapsed < GatherStart)
            next = Math.Min(next, MathF.BitDecrement(GatherStart));
        if (!captainsGathered && Elapsed < CaptainStart)
            next = Math.Min(next, MathF.BitDecrement(CaptainStart));
        if (!captainsArrived && Elapsed < CoinZoomStart)
            next = Math.Min(next, MathF.BitDecrement(CoinZoomStart));
        Elapsed = next;
    }
}
