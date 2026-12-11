namespace RaylibPixelFootball.Game;

internal enum KickoffUserRole { Kick, Receive }

internal readonly record struct PlayerKick(float Direction, float Power);

// The player aims sideways and times a moving power marker before the run-up.
internal sealed class KickoffControl
{
    public const float AimSpeed = 1.5f;
    public const float PowerCycleSeconds = 1.8f;
    private float _elapsed;

    public float Direction { get; private set; }
    public float Power
    {
        get
        {
            float phase = (_elapsed / PowerCycleSeconds) % 1f;
            return 1f - MathF.Abs(2f * phase - 1f);
        }
    }
    public bool Kicked { get; private set; }

    public void Reset()
    {
        Direction = 0f;
        _elapsed = 0f;
        Kicked = false;
    }

    public void Update(float deltaTime, float horizontal)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (!float.IsFinite(horizontal))
            throw new ArgumentOutOfRangeException(nameof(horizontal));
        if (Kicked) return;
        Direction = Math.Clamp(Direction + Math.Clamp(horizontal, -1f, 1f)
            * AimSpeed * deltaTime, -1f, 1f);
        _elapsed += deltaTime;
    }

    public PlayerKick Kick()
    {
        if (Kicked) throw new InvalidOperationException("Kick has already started.");
        Kicked = true;
        return new PlayerKick(Direction, Power);
    }
}
