using System.Numerics;

namespace RaylibPixelFootball.Game;

// Keeps the kicker behind the placed ball until the approach is complete.
internal sealed class KickoffRunup
{
    public const float DurationSeconds = 0.55f;
    public const float Distance = 18f;
    public const float BallOffset = PlayerEntity.DisplaySize;

    private Vector2 _start;
    private Vector2 _contact;
    private Vector2 _ball;
    private float _elapsed;

    public Vector2 StartPosition => _start;
    public Vector2 ContactPosition => _contact;
    public Vector2 BallPosition => _ball;
    public bool Complete => _elapsed >= DurationSeconds;

    public void Begin(Vector2 contact, Vector2 returner)
    {
        Vector2 towardReturner = returner - contact;
        if (towardReturner.LengthSquared() <= 0f)
            throw new ArgumentException("The returner must be away from the kicker.", nameof(returner));
        Vector2 direction = Vector2.Normalize(towardReturner);
        _contact = contact;
        _ball = contact + direction * BallOffset;
        _start = contact - direction * Distance;
        _elapsed = 0f;
    }

    public Vector2 Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        _elapsed = Math.Min(DurationSeconds, _elapsed + deltaTime);
        return Vector2.Lerp(_start, _contact, _elapsed / DurationSeconds);
    }
}
