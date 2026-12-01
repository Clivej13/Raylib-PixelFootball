using System.Numerics;

namespace RaylibPixelFootball.Game;

internal enum RefereeCall { FlagThrow, Whistle, Holding }

internal sealed class RefereeCrew
{
    internal const int FramesPerClip = 8;
    internal const int FrameSize = 64;
    internal const float DisplaySize = 12f;
    private const float FollowSpeed = 44f;
    private const float IdleFrameSeconds = 0.1f;
    private static readonly float[][] Durations =
    [
        [0.08f, 0.08f, 0.06f, 0.06f, 0.07f, 0.07f, 0.08f, 0.16f],
        [0.09f, 0.08f, 0.07f, 0.09f, 0.10f, 0.08f, 0.10f, 0.13f],
        [0.09f, 0.08f, 0.07f, 0.09f, 0.14f, 0.14f, 0.09f, 0.12f]
    ];
    private static readonly Vector2[] Offsets =
    [
        new(40f, -58f), new(280f, -24f),
        new(40f, 30f), new(280f, 64f)
    ];
    private readonly Official[] _officials = Offsets.Select(_ => new Official()).ToArray();
    private Vector2 _conferenceMidfield;
    private bool _tossFormation;
    private Official? _spotter;
    private Vector2 _spotTarget;

    public IReadOnlyList<Official> Officials => _officials;
    public Official? Spotter => _spotter;
    public bool SpotterArrived => _spotter is not null
        && Vector2.DistanceSquared(_spotter.Position, _spotTarget) <= 1f;

    public void Reset(Vector2 playPosition, float fieldTop, float fieldBottom)
    {
        _spotter = null;
        for (int index = 0; index < _officials.Length; index++)
        {
            Official official = _officials[index];
            official.Position = Target(index, playPosition.Y, fieldTop, fieldBottom);
            official.Call = null;
            official.CoinToss = false;
            official.Frame = 0;
            official.Elapsed = 0f;
            official.RunFrame = 0;
            official.RunElapsed = 0f;
            official.IdleFrame = 0;
            official.IdleElapsed = 0f;
            official.Direction = 4;
            official.IsRunning = false;
        }
    }

    public void BeginConference(Vector2 midfield)
    {
        _conferenceMidfield = midfield;
        _tossFormation = false;
        _spotter = null;
        for (int index = 0; index < _officials.Length; index++)
        {
            Official official = _officials[index];
            official.Position = CoinTossLayout.WarmupRefereePosition(index, midfield);
            official.Call = null;
            official.CoinToss = false;
            official.Frame = 0;
            official.Elapsed = 0f;
            official.RunFrame = 0;
            official.RunElapsed = 0f;
            official.IdleFrame = 0;
            official.IdleElapsed = 0f;
            official.Direction = 4;
            official.IsRunning = false;
        }
    }

    public void MoveToTossFormation() => _tossFormation = true;

    public void PlaceAtTossFormation()
    {
        _tossFormation = true;
        for (int index = 0; index < _officials.Length; index++)
            _officials[index].Position = CoinTossLayout.RefereePosition(
                index, _conferenceMidfield);
    }

    public Official BeginSpotting(Vector2 target)
    {
        _spotter = _officials.MinBy(official =>
            Vector2.DistanceSquared(official.Position, target))!;
        _spotTarget = target;
        _spotter.Call = null;
        _spotter.CoinToss = false;
        return _spotter;
    }

    public void SetSpotTarget(Vector2 target) => _spotTarget = target;

    public void EndSpotting() => _spotter = null;

    public void BeginCoinToss()
    {
        Official official = _officials[CoinTossLayout.TossRefereeIndex];
        official.Call = RefereeCall.FlagThrow;
        official.CoinToss = true;
        official.Frame = 0;
        official.Elapsed = 0f;
        official.IdleFrame = 0;
        official.IdleElapsed = 0f;
    }

    public void UpdateConference(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        for (int index = 0; index < _officials.Length; index++)
        {
            Official official = _officials[index];
            Vector2 target = _tossFormation
                ? CoinTossLayout.RefereePosition(index, _conferenceMidfield)
                : CoinTossLayout.WarmupRefereePosition(index, _conferenceMidfield);
            MoveToward(official, target, deltaTime);
            if (official.Call is not null)
            {
                AdvanceCall(official, deltaTime, official.CoinToss ? 2f : 1f);
                continue;
            }
            if (!official.IsRunning) AdvanceIdle(official, deltaTime);
        }
    }

    public void Update(float deltaTime, Vector2 playPosition, float fieldTop, float fieldBottom)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        for (int index = 0; index < _officials.Length; index++)
        {
            Official official = _officials[index];
            Vector2 target = ReferenceEquals(official, _spotter)
                ? _spotTarget : Target(index, playPosition.Y, fieldTop, fieldBottom);
            MoveToward(official, target, deltaTime);
            if (official.Call is not null)
                AdvanceCall(official, deltaTime, 1f);
            else if (!official.IsRunning)
                AdvanceIdle(official, deltaTime);
        }
    }

    private static void MoveToward(Official official, Vector2 target, float deltaTime)
    {
        Vector2 offset = target - official.Position;
        float distance = offset.Length();
        float travel = Math.Min(distance, FollowSpeed * deltaTime);
        Vector2 movement = distance > 0.0001f
            ? offset / distance * travel : Vector2.Zero;
        official.Position += movement;
        official.IsRunning = movement.LengthSquared() > 0.000001f;
        if (!official.IsRunning)
        {
            official.RunFrame = 0;
            official.RunElapsed = 0f;
            return;
        }
        official.Direction = PlayerEntity.DirectionFromMovement(movement);
        official.RunElapsed += travel / FollowSpeed;
        const float runFrameSeconds = 0.07f;
        while (official.RunElapsed + 0.000001f >= runFrameSeconds)
        {
            official.RunElapsed = Math.Max(0f, official.RunElapsed - runFrameSeconds);
            official.RunFrame = (official.RunFrame + 1) % FramesPerClip;
        }
        official.IdleFrame = 0;
        official.IdleElapsed = 0f;
    }

    private static void AdvanceIdle(Official official, float deltaTime)
    {
        official.IdleElapsed += deltaTime;
        while (official.IdleElapsed + 0.000001f >= IdleFrameSeconds)
        {
            official.IdleElapsed = Math.Max(0f,
                official.IdleElapsed - IdleFrameSeconds);
            official.IdleFrame = (official.IdleFrame + 1) % FramesPerClip;
        }
    }

    private static void AdvanceCall(Official official, float deltaTime, float timeScale)
    {
        RefereeCall call = official.Call!.Value;
        official.Elapsed += deltaTime;
        float[] durations = Durations[(int)call];
        while (official.Frame < FramesPerClip
            && official.Elapsed >= durations[official.Frame] * timeScale)
        {
            official.Elapsed -= durations[official.Frame] * timeScale;
            official.Frame++;
        }
        if (official.Frame < FramesPerClip) return;
        official.Call = null;
        official.CoinToss = false;
        official.Frame = 0;
        official.Elapsed = 0f;
    }

    public void Signal(RefereeCall call, Vector2 eventPosition)
    {
        Official official = _officials
            .Where(candidate => candidate.Call is null)
            .MinBy(candidate => Vector2.DistanceSquared(candidate.Position, eventPosition))
            ?? _officials.MinBy(candidate =>
                Vector2.DistanceSquared(candidate.Position, eventPosition))!;
        official.Call = call;
        official.CoinToss = false;
        official.Frame = 0;
        official.Elapsed = 0f;
        official.IdleFrame = 0;
        official.IdleElapsed = 0f;
    }

    private static Vector2 Target(int index, float playY, float fieldTop, float fieldBottom) =>
        new(Offsets[index].X,
            Math.Clamp(playY + Offsets[index].Y, fieldTop + 24f, fieldBottom - 12f));

    internal sealed class Official
    {
        public Vector2 Position { get; internal set; }
        public RefereeCall? Call { get; internal set; }
        public bool CoinToss { get; internal set; }
        public int Frame { get; internal set; }
        internal float Elapsed { get; set; }
        public bool IsRunning { get; internal set; }
        public int Direction { get; internal set; }
        public int RunFrame { get; internal set; }
        internal float RunElapsed { get; set; }
        public int IdleFrame { get; internal set; }
        internal float IdleElapsed { get; set; }
        public int RunSheetFrame => Direction * FramesPerClip + RunFrame;
        public int IdleSheetFrame => Direction * FramesPerClip + IdleFrame;
        public int CallSheetFrame => Call is { } call
            ? (int)call * FramesPerClip + Frame
            : throw new InvalidOperationException("No referee call is active.");
    }
}
