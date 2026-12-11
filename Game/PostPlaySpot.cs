using System.Numerics;

namespace RaylibPixelFootball.Game;

internal enum PostPlaySpotStage { Inactive, Approach, Throw, Carry, Complete }

// Lets an official collect the dead ball while the roster walks off.
internal sealed class PostPlaySpot
{
    private const float ThrowSeconds = 0.45f;
    private RefereeCrew? _crew;
    private RefereeCrew.Official? _spotter;
    private PlayerEntity? _thrower;
    private Vector2 _throwStart;
    private Vector2 _spot;
    private float _elapsed;

    public PostPlaySpotStage Stage { get; private set; }
    public bool Active => Stage != PostPlaySpotStage.Inactive;
    public bool Complete => Stage == PostPlaySpotStage.Complete;
    public bool BallReceived => Stage is PostPlaySpotStage.Carry
        or PostPlaySpotStage.Complete;
    public bool BallVisible { get; private set; }
    public Vector2 BallPosition { get; private set; }
    public Vector2 SpotPosition => _spot;
    public int BallFrame => Stage == PostPlaySpotStage.Throw
        ? 8 + Math.Min(7, (int)(_elapsed / 0.06f)) : 0;

    public void Begin(PlayerEntity? thrower, Vector2 deadBall,
        RefereeCrew crew, float fieldTop, float fieldBottom,
        Vector2? requestedSpot = null)
    {
        if (Active) throw new InvalidOperationException("Ball spotting is already active.");
        _crew = crew;
        _thrower = thrower;
        _spot = new Vector2(160f, Math.Clamp((requestedSpot ?? deadBall).Y,
            fieldTop + FieldPlayBounds.EndZoneInset,
            fieldBottom - FieldPlayBounds.EndZoneInset));
        Vector2 approach = thrower is null ? deadBall
            : thrower.Position + new Vector2(
                thrower.Position.X <= 160f ? -14f : 14f, 0f);
        approach = Vector2.Clamp(approach,
            new Vector2(FieldPlayBounds.LeftSideline + 8f, fieldTop + 18f),
            new Vector2(FieldPlayBounds.RightSideline - 8f, fieldBottom - 6f));
        _spotter = crew.BeginSpotting(approach);
        BallPosition = deadBall;
        BallVisible = true;
        _elapsed = 0f;
        Stage = PostPlaySpotStage.Approach;
    }

    public void Update(float deltaTime, Vector2 playPosition,
        float fieldTop, float fieldBottom)
    {
        if (!Active || Complete) return;
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        RefereeCrew crew = _crew!;
        RefereeCrew.Official spotter = _spotter!;
        crew.Update(deltaTime, playPosition, fieldTop, fieldBottom);
        switch (Stage)
        {
            case PostPlaySpotStage.Approach:
                if (!crew.SpotterArrived || _thrower?.IsDowned == true) break;
                if (_thrower is null)
                {
                    Stage = PostPlaySpotStage.Carry;
                    crew.SetSpotTarget(_spot);
                    break;
                }
                _thrower.FaceIdle(PlayerEntity.DirectionFromMovement(
                    spotter.Position - _thrower.Position));
                _thrower.StartAction(PlayerAnimationKind.Throw, interrupt: true);
                _throwStart = _thrower.Position - new Vector2(0f, 4f);
                _elapsed = 0f;
                BallPosition = _throwStart;
                BallVisible = true;
                Stage = PostPlaySpotStage.Throw;
                break;
            case PostPlaySpotStage.Throw:
                _elapsed = Math.Min(ThrowSeconds, _elapsed + deltaTime);
                float progress = _elapsed / ThrowSeconds;
                BallPosition = Vector2.Lerp(_throwStart, spotter.Position, progress)
                    - new Vector2(0f, 9f * MathF.Sin(progress * MathF.PI));
                if (_elapsed >= ThrowSeconds)
                {
                    Stage = PostPlaySpotStage.Carry;
                    crew.SetSpotTarget(_spot);
                }
                break;
            case PostPlaySpotStage.Carry:
                BallPosition = spotter.Position - new Vector2(0f, 5f);
                if (!crew.SpotterArrived) break;
                BallPosition = _spot;
                Stage = PostPlaySpotStage.Complete;
                crew.EndSpotting();
                break;
        }
    }

    public void Reset()
    {
        _crew?.EndSpotting();
        _crew = null;
        _spotter = null;
        _thrower = null;
        _elapsed = 0f;
        BallVisible = false;
        Stage = PostPlaySpotStage.Inactive;
    }
}
