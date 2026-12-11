using System.Numerics;

namespace RaylibPixelFootball.Game;

internal enum KickoffPhase { Windup, Flight, Bounce, Loose, Return, Dead }
internal enum KickAim { Left = -1, Center = 0, Right = 1 }
internal enum KickoffEndReason { None, OutOfBounds, EndZone, Tackled, Touchback, KickOutOfBounds, Safety }

internal readonly record struct BallPickupCandidate(int PlayerId, Vector2 Position,
    PlayerAttributes Attributes, CatchFactors Factors = default);

internal sealed class KickoffPlay
{
    public static float WindupSeconds => ActionProfiles.Weights.Kickoff.WindupSeconds;
    public static float FlightSeconds => ActionProfiles.Weights.Kickoff.FlightSeconds;
    public static float CatchRadius => ActionProfiles.Weights.Kickoff.CatchRadius;
    public static float BounceCatchRadius =>
        ActionProfiles.Weights.Kickoff.BounceCatchRadius;
    private static float[] BounceFrameSeconds =>
        ActionProfiles.Weights.Kickoff.BounceFrameSeconds;
    private readonly BallPossession _possession = new();
    private readonly CatchHandler _catchHandler;
    private readonly IActionRandom _kickRandom;
    private readonly CpuKickPlanner _cpuPlanner;
    private PlayerAttributes _returnerAttributes = PlayerAttributes.KickoffReturnTeam(0);
    private Vector2 _origin;
    private Vector2 _landing;
    private float _receivingEndLineY;
    private int _kickDirection;
    private Vector2 _bounceOrigin;
    private Vector2 _bounceTarget;
    private float _bounceRadius;
    private bool _bounceInProgress;
    private int _bounceCount;
    private float _elapsed;
    private int _bounceStartFrame = 16;

    public KickoffPlay(ActionResolver? resolver = null, ActionConfig? catchProfile = null,
        IActionRandom? kickRandom = null)
    {
        _catchHandler = new CatchHandler(resolver ?? new ActionResolver(), catchProfile);
        _kickRandom = kickRandom ?? new SharedActionRandom();
        _cpuPlanner = new CpuKickPlanner(_kickRandom);
    }

    public KickoffPhase Phase { get; private set; } = KickoffPhase.Windup;
    public KickAim Aim { get; private set; } = KickAim.Center;
    public KickoffEndReason EndReason { get; private set; }
    public BallPossession Ball => _possession;
    public ActionResult? LastCatchResult { get; private set; }
    public int? LastCatchPlayerId { get; private set; }
    public Vector2 BallPosition { get; private set; }
    public Vector2 LandingPosition => _landing;
    public Vector2 IntendedLandingPosition { get; private set; }
    public float IntendedDistanceYards { get; private set; }
    public float BouncePossibilityRadius => _bounceInProgress ? _bounceRadius : 0f;
    public Vector2 MarkerPosition => Phase == KickoffPhase.Bounce && _bounceInProgress
        ? BallPosition : _landing;
    public Vector2 PursuitTarget => Phase switch
    {
        KickoffPhase.Bounce when _bounceInProgress => _bounceTarget,
        KickoffPhase.Loose => BallPosition,
        _ => _landing
    };
    public bool LandingMarkerVisible => Phase is KickoffPhase.Windup or KickoffPhase.Flight
        || Phase == KickoffPhase.Bounce && _bounceInProgress;
    public float LandingMarkerSize
    {
        get
        {
            KickoffWeights weights = ActionProfiles.Weights.Kickoff;
            if (Phase == KickoffPhase.Bounce && _bounceInProgress)
            {
                float progress = Math.Clamp(_elapsed / CurrentBounceDuration, 0f, 1f);
                float possibleLandingDiameter = MathF.Max(weights.LandingMarkerEndSize,
                    2f * _bounceRadius);
                return weights.LandingMarkerEndSize
                    + (possibleLandingDiameter - weights.LandingMarkerEndSize)
                    * MathF.Sin(progress * MathF.PI);
            }
            float flightProgress = Phase == KickoffPhase.Flight
                ? Math.Clamp(_elapsed / weights.FlightSeconds, 0f, 1f) : 0f;
            return weights.LandingMarkerStartSize
                + (weights.LandingMarkerEndSize - weights.LandingMarkerStartSize)
                * flightProgress;
        }
    }
    private static float BounceDuration => BounceFrameSeconds.Sum();
    private float BounceScale => MathF.Pow(ActionProfiles.Weights.Kickoff.BounceDecay,
        _bounceCount - 1);
    private float CurrentBounceDuration => BounceDuration * BounceScale;
    public Vector2 CameraTarget => BallPosition;
    public int BallFrame { get; private set; }
    public string Status => Phase switch
    {
        KickoffPhase.Windup => "KICKOFF  |  Kicker winding up",
        KickoffPhase.Flight => "KICKOFF  |  Track the ball to the returner",
        KickoffPhase.Bounce when _possession.State == BallPossessionState.Bobbling =>
            "BOBBLE  |  Stay near the ball",
        KickoffPhase.Bounce when _possession.State == BallPossessionState.Deflected =>
            "DEFLECTION  |  Ball still live",
        KickoffPhase.Bounce => "LOOSE BALL  |  Run to recover it",
        KickoffPhase.Loose => "LOOSE BALL  |  Run to recover it",
        KickoffPhase.Return when _possession.State == BallPossessionState.UnsecuredPossession =>
            "UNSECURED  |  Protect the ball",
        KickoffPhase.Return when _possession.State == BallPossessionState.SecuringPossession =>
            "SECURING  |  Finish the catch",
        KickoffPhase.Return => "RETURN  |  Coverage chasing the carrier",
        KickoffPhase.Dead when EndReason == KickoffEndReason.OutOfBounds =>
            "OUT OF BOUNDS  |  Press K to choose next play",
        KickoffPhase.Dead when EndReason == KickoffEndReason.EndZone =>
            "END ZONE  |  Press K to choose next play",
        KickoffPhase.Dead when EndReason == KickoffEndReason.Tackled =>
            "TACKLED  |  Press K to choose next play",
        KickoffPhase.Dead when EndReason == KickoffEndReason.Touchback =>
            "TOUCHBACK  |  Press K to choose next play",
        KickoffPhase.Dead when EndReason == KickoffEndReason.KickOutOfBounds =>
            "KICK OUT OF BOUNDS - FOUL  |  Press K to choose next play",
        KickoffPhase.Dead when EndReason == KickoffEndReason.Safety =>
            "SAFETY  |  Press K to choose next play",
        _ => "PLAY OVER  |  Press K to choose next play"
    };

    // Explicit target path used by deterministic tests and future set plays.
    public void Begin(Vector2 kicker, Vector2 returner, PlayerAttributes? attributes = null)
    {
        int direction = Math.Sign(returner.Y - kicker.Y);
        if (direction == 0)
            throw new ArgumentException("Kicker and returner must be at different field depths.");
        float endLine = direction < 0 ? -170f : 350f;
        BeginAt(kicker, returner, KickAim.Center, attributes, endLine, direction);
    }

    public void BeginCpuKick(Vector2 kicker, Vector2 returner,
        PlayerAttributes? attributes = null, float fieldTop = -170f,
        float fieldBottom = 350f)
    {
        int direction = Math.Sign(returner.Y - kicker.Y);
        if (direction == 0)
            throw new ArgumentException("Kicker and returner must be at different field depths.");
        KickIntent intent = _cpuPlanner.Choose(
            (attributes ?? PlayerAttributes.KickoffReturnTeam(0)).Get(PlayerAttribute.Returning));
        KickoffWeights weights = ActionProfiles.Weights.Kickoff;
        float endLine = direction < 0 ? fieldTop : fieldBottom;
        int distanceYards = intent.Touchback
            ? (int)MathF.Ceiling(MathF.Abs(endLine - kicker.Y)
                / PlayerEntity.WorldUnitsPerYard) + weights.TouchbackOvershootYards
            : intent.DistanceYards;
        float fieldCenter = (FieldPlayBounds.LeftSideline
            + FieldPlayBounds.RightSideline) / 2f;
        Vector2 intended = new(
            fieldCenter + (int)intent.Lane * weights.AimLaneOffset,
            kicker.Y + direction * distanceYards * PlayerEntity.WorldUnitsPerYard);
        BeginAt(kicker, intended, intent.Lane, attributes, endLine, direction);
    }

    public void BeginPlayerKick(Vector2 kicker, Vector2 returner,
        float direction, float power, PlayerAttributes? attributes = null,
        float fieldTop = -170f, float fieldBottom = 350f)
    {
        if (!float.IsFinite(direction) || direction is < -1f or > 1f)
            throw new ArgumentOutOfRangeException(nameof(direction));
        if (!float.IsFinite(power) || power is < 0f or > 1f)
            throw new ArgumentOutOfRangeException(nameof(power));
        int kickDirection = Math.Sign(returner.Y - kicker.Y);
        if (kickDirection == 0)
            throw new ArgumentException("Kicker and returner must be at different field depths.");
        float endLine = kickDirection < 0 ? fieldTop : fieldBottom;
        KickoffWeights weights = ActionProfiles.Weights.Kickoff;
        float maximumYards = MathF.Abs(endLine - kicker.Y)
            / PlayerEntity.WorldUnitsPerYard + weights.TouchbackOvershootYards;
        float minimumYards = weights.MinimumShortTargetYards;
        float distanceYards = minimumYards
            + (maximumYards - minimumYards) * power;
        float fieldCenter = (FieldPlayBounds.LeftSideline
            + FieldPlayBounds.RightSideline) / 2f;
        Vector2 intended = new(
            fieldCenter + direction * weights.AimLaneOffset,
            kicker.Y + kickDirection * distanceYards * PlayerEntity.WorldUnitsPerYard);
        KickAim lane = direction < -0.33f ? KickAim.Left
            : direction > 0.33f ? KickAim.Right : KickAim.Center;
        BeginAt(kicker, intended, lane, attributes, endLine, kickDirection);
    }

    private void BeginAt(Vector2 kicker, Vector2 intended, KickAim lane,
        PlayerAttributes? attributes, float receivingEndLineY, int direction)
    {
        _origin = kicker;
        _receivingEndLineY = receivingEndLineY;
        _kickDirection = direction;
        Aim = lane;
        IntendedLandingPosition = intended;
        IntendedDistanceYards = MathF.Abs(intended.Y - kicker.Y)
            / PlayerEntity.WorldUnitsPerYard;
        KickoffWeights weights = ActionProfiles.Weights.Kickoff;
        int offsetX = _kickRandom.NextInclusive(-weights.LandingSpreadX,
            weights.LandingSpreadX);
        int offsetY = _kickRandom.NextInclusive(-weights.LandingSpreadY,
            weights.LandingSpreadY);
        if (Math.Abs(offsetX) > weights.LandingSpreadX
            || Math.Abs(offsetY) > weights.LandingSpreadY)
            throw new InvalidOperationException("Kick RNG returned an out-of-range offset.");
        _landing = intended + new Vector2(offsetX, offsetY);
        _returnerAttributes = attributes ?? PlayerAttributes.KickoffReturnTeam(0);
        _possession.PlaceForKick(kicker);
        BallPosition = kicker;
        BallFrame = 0;
        LastCatchResult = null;
        LastCatchPlayerId = null;
        EndReason = KickoffEndReason.None;
        _elapsed = 0f;
        _bounceStartFrame = 16;
        _bounceOrigin = _landing;
        _bounceTarget = _landing;
        _bounceRadius = 0f;
        _bounceInProgress = false;
        _bounceCount = 0;
        Phase = KickoffPhase.Windup;
    }

    public void Update(float deltaTime, Vector2 returner, CatchFactors factors = default)
        => Update(deltaTime, returner, [new BallPickupCandidate(0, returner,
            _returnerAttributes, factors)]);

    public void Update(float deltaTime, Vector2 returner,
        IReadOnlyList<BallPickupCandidate> candidates)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        while (deltaTime > 0f)
        {
            float step = Math.Min(deltaTime, 0.05f);
            Step(step, returner, candidates);
            deltaTime -= step;
        }
    }

    private void Step(float deltaTime, Vector2 returner,
        IReadOnlyList<BallPickupCandidate> candidates)
    {
        switch (Phase)
        {
            case KickoffPhase.Windup:
                _elapsed += deltaTime;
                BallPosition = _origin;
                if (_elapsed >= WindupSeconds)
                {
                    _possession.BeginFlight(_origin, BallPlayType.Kickoff);
                    BallFrame = 8;
                    Phase = KickoffPhase.Flight;
                    _elapsed = 0f;
                }
                break;
            case KickoffPhase.Flight:
                float previousProgress = _elapsed / FlightSeconds;
                _elapsed = Math.Min(FlightSeconds, _elapsed + deltaTime);
                float progress = _elapsed / FlightSeconds;
                Vector2 ground = Vector2.Lerp(_origin, _landing, progress);
                Vector2 previousGround = Vector2.Lerp(_origin, _landing, previousProgress);
                if (TryEndKickAtBoundary(previousGround, ground)) break;
                BallPosition = ground - new Vector2(0f,
                    MathF.Sin(progress * MathF.PI) * ActionProfiles.Weights.Kickoff.ArcHeight);
                _possession.SetFlightPosition(BallPosition);
                BallFrame = 8 + ((int)(_elapsed /
                    ActionProfiles.Weights.Kickoff.SpiralFrameSeconds) % 8);
                if (_elapsed >= FlightSeconds)
                {
                    BallPosition = _landing;
                    _possession.SetFlightPosition(_landing);
                    _elapsed = 0f;
                    if (ClosestCandidate(candidates, _landing, CatchRadius) is { } catcher)
                        AttemptCatch(catcher);
                    else
                    {
                        _possession.LandAt(_landing);
                        StartBounce(returner);
                    }
                }
                break;
            case KickoffPhase.Bounce:
                if (_bounceInProgress)
                {
                    float previousBounceProgress = _elapsed / CurrentBounceDuration;
                    _elapsed = Math.Min(CurrentBounceDuration, _elapsed + deltaTime);
                    float bounceProgress = _elapsed / CurrentBounceDuration;
                    Vector2 groundPath = Vector2.Lerp(_bounceOrigin, _bounceTarget,
                        bounceProgress);
                    Vector2 previousGroundPath = Vector2.Lerp(_bounceOrigin,
                        _bounceTarget, previousBounceProgress);
                    if (TryEndKickAtBoundary(previousGroundPath, groundPath)) break;
                    BallPosition = groundPath - new Vector2(0f,
                        MathF.Sin(bounceProgress * MathF.PI)
                        * ActionProfiles.Weights.Kickoff.BounceArcHeight * BounceScale);
                    _possession.MoveLooseBall(BallPosition);
                }
                else
                {
                    _possession.Update(deltaTime, null, _landing.Y);
                    BallPosition = _possession.Position;
                    _elapsed += deltaTime;
                    if (_possession.State == BallPossessionState.LooseBall)
                        BeginGroundBounce();
                }
                BallFrame = _bounceStartFrame + BounceFrame(_bounceInProgress
                    ? _elapsed / CurrentBounceDuration * BounceDuration : _elapsed);
                if (_possession.CanAttemptCatch
                    && ClosestCandidate(candidates, BallPosition, BounceCatchRadius) is { } bounceCatcher)
                    AttemptCatch(bounceCatcher);
                else if (_bounceInProgress && _elapsed >= CurrentBounceDuration)
                {
                    if (_bounceCount < ActionProfiles.Weights.Kickoff.BounceCount)
                        BeginGroundBounce();
                    else
                    {
                        _bounceInProgress = false;
                        Phase = KickoffPhase.Loose;
                    }
                }
                else if (_possession.State == BallPossessionState.DeadBall)
                    Phase = KickoffPhase.Dead;
                break;
            case KickoffPhase.Loose:
                if (_possession.CanAttemptCatch
                    && ClosestCandidate(candidates, BallPosition, BounceCatchRadius) is { } looseCatcher)
                    AttemptCatch(looseCatcher);
                break;
            case KickoffPhase.Return:
                Vector2 carrierPosition = returner;
                foreach (BallPickupCandidate candidate in candidates)
                    if (candidate.PlayerId == _possession.CarrierId)
                    {
                        carrierPosition = candidate.Position;
                        break;
                    }
                _possession.Update(deltaTime, carrierPosition, _landing.Y);
                BallPosition = _possession.Position;
                BallFrame = 0;
                break;
        }
    }

    private static BallPickupCandidate? ClosestCandidate(
        IReadOnlyList<BallPickupCandidate> candidates, Vector2 ball, float radius)
    {
        BallPickupCandidate? closest = null;
        float distance = radius * radius;
        foreach (BallPickupCandidate candidate in candidates)
        {
            float candidateDistance = Vector2.DistanceSquared(candidate.Position, ball);
            if (candidateDistance > distance) continue;
            distance = candidateDistance;
            closest = candidate;
        }
        return closest;
    }

    private void AttemptCatch(BallPickupCandidate candidate)
    {
        LastCatchPlayerId = candidate.PlayerId;
        LastCatchResult = _catchHandler.Attempt(_possession, candidate.Attributes,
            candidate.Factors, candidate.PlayerId, candidate.Position);
        if (_possession.IsCarried)
        {
            Phase = KickoffPhase.Return;
            BallPosition = _possession.Position;
            BallFrame = 0;
        }
        else
            StartBounce(candidate.Position);
    }

    private void StartBounce(Vector2 returner)
    {
        float missX = MathF.Abs(returner.X - _landing.X);
        float missY = MathF.Abs(returner.Y - _landing.Y);
        _bounceStartFrame = missX >= 12f ? 32 : missY >= 12f ? 24 : 16;
        _elapsed = 0f;
        BallFrame = _bounceStartFrame;
        _bounceInProgress = false;
        _bounceCount = 0;
        Phase = KickoffPhase.Bounce;
        if (_possession.State == BallPossessionState.LooseBall)
            BeginGroundBounce();
    }

    private void BeginGroundBounce()
    {
        KickoffWeights weights = ActionProfiles.Weights.Kickoff;
        _bounceOrigin = _possession.Position;
        float scale = MathF.Pow(weights.BounceDecay, _bounceCount);
        int spreadX = (int)MathF.Round(weights.BounceSpreadX * scale);
        int spreadY = (int)MathF.Round(weights.BounceSpreadY * scale);
        _bounceRadius = MathF.Sqrt((float)spreadX * spreadX + (float)spreadY * spreadY);
        int offsetX = _kickRandom.NextInclusive(-spreadX, spreadX);
        int offsetY = _kickRandom.NextInclusive(-spreadY, spreadY);
        if (Math.Abs(offsetX) > spreadX || Math.Abs(offsetY) > spreadY)
            throw new InvalidOperationException("Bounce RNG returned an out-of-range offset.");
        _bounceTarget = _bounceOrigin + new Vector2(offsetX, offsetY);
        _elapsed = 0f;
        _bounceCount++;
        _bounceInProgress = true;
    }

    private bool TryEndKickAtBoundary(Vector2 start, Vector2 end)
    {
        float sideTime = float.PositiveInfinity;
        float sideX = 0f;
        if (start.X > FieldPlayBounds.LeftSideline
            && end.X <= FieldPlayBounds.LeftSideline)
        {
            sideX = FieldPlayBounds.LeftSideline;
            sideTime = (sideX - start.X) / (end.X - start.X);
        }
        else if (start.X < FieldPlayBounds.RightSideline
            && end.X >= FieldPlayBounds.RightSideline)
        {
            sideX = FieldPlayBounds.RightSideline;
            sideTime = (sideX - start.X) / (end.X - start.X);
        }

        float backTime = float.PositiveInfinity;
        if ((_kickDirection < 0 && start.Y > _receivingEndLineY
                && end.Y <= _receivingEndLineY)
            || (_kickDirection > 0 && start.Y < _receivingEndLineY
                && end.Y >= _receivingEndLineY))
            backTime = (_receivingEndLineY - start.Y) / (end.Y - start.Y);

        if (float.IsPositiveInfinity(sideTime) && float.IsPositiveInfinity(backTime))
            return false;
        if (sideTime <= backTime)
            EndKick(KickoffEndReason.KickOutOfBounds,
                new Vector2(sideX, Vector2.Lerp(start, end, sideTime).Y));
        else
            EndKick(KickoffEndReason.Touchback,
                new Vector2(Vector2.Lerp(start, end, backTime).X, _receivingEndLineY));
        return true;
    }

    private void EndKick(KickoffEndReason reason, Vector2 position)
    {
        BallPosition = position;
        _possession.MarkDead(BallDeadReason.EndOfPlay, position);
        EndReason = reason;
        Phase = KickoffPhase.Dead;
    }

    public void FumbleAt(Vector2 position)
    {
        if (Phase != KickoffPhase.Return)
            throw new InvalidOperationException("Only a carrier can fumble.");
        _possession.LosePossession(position);
        BallPosition = position;
        Phase = KickoffPhase.Loose;
    }

    public void EndReturn(KickoffEndReason reason = KickoffEndReason.Tackled)
    {
        if (reason == KickoffEndReason.None)
            throw new ArgumentOutOfRangeException(nameof(reason));
        if (Phase is not (KickoffPhase.Return or KickoffPhase.Loose)) return;
        EndReason = reason;
        _possession.MarkDead(BallDeadReason.EndOfPlay);
        Phase = KickoffPhase.Dead;
    }

    private static int BounceFrame(float elapsed)
    {
        float total = 0f;
        for (int index = 0; index < BounceFrameSeconds.Length; index++)
        {
            total += BounceFrameSeconds[index];
            if (elapsed < total) return index;
        }
        return BounceFrameSeconds.Length - 1;
    }

    internal static bool Near(Vector2 a, Vector2 b, float radius) =>
        Vector2.DistanceSquared(a, b) <= radius * radius;
}
