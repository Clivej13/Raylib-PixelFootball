namespace RaylibPixelFootball.Game;

// Both marker sheets contain 16 rotation frames in one horizontal row.
internal sealed class MarkerPlayback
{
    public const int FrameCount = 16;
    public const float FramesPerSecond = 16f;
    private double _elapsed;

    public int Frame => (int)(_elapsed * FramesPerSecond) % FrameCount;

    public void Update(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        _elapsed += deltaTime;
    }

    public void Reset() => _elapsed = 0.0;
}
