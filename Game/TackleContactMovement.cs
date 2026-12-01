using System.Numerics;

namespace RaylibPixelFootball.Game;

// Carries the existing tackler into the pile during the tackle animation.
internal sealed class TackleContactMovement
{
    private readonly PlayerEntity _tackler;
    private readonly PlayerEntity _carrier;
    private readonly Vector2 _start;
    private readonly float _duration;
    private float _elapsed;

    public TackleContactMovement(PlayerEntity tackler, PlayerEntity carrier,
        float duration)
    {
        if (!float.IsFinite(duration) || duration <= 0f)
            throw new ArgumentOutOfRangeException(nameof(duration));
        _tackler = tackler;
        _carrier = carrier;
        _start = tackler.Position;
        _duration = duration;
    }

    public bool Complete { get; private set; }

    public void Update(float deltaTime, float fieldTop, float fieldBottom)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (Complete) return;

        _elapsed = Math.Min(_duration, _elapsed + deltaTime);
        Vector2 destination = Vector2.Lerp(_start, _carrier.Position,
            _elapsed / _duration);
        _tackler.MoveEngaged(destination - _tackler.Position, fieldTop, fieldBottom);
        Complete = _elapsed >= _duration;
    }
}
