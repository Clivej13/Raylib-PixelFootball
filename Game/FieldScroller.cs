using System.Numerics;

namespace RaylibPixelFootball.Game;

// Tracks the top edge and visible height of a vertical field viewport.
internal sealed class FieldScroller
{
    private const float FramingMargin = 16f;
    private const float ZoomInUnitsPerSecond = 180f;
    private readonly float _viewHeight;
    private readonly float _edgeBuffer;
    private readonly float _scoringLead;
    private readonly float _playerHeight;
    private float _fieldTop;
    private float _fieldBottom;

    public float Top { get; private set; }
    public float ViewHeight { get; private set; }

    public FieldScroller(float viewHeight, float edgeBuffer, float playerHeight,
        float scoringLead = 0f)
    {
        if (!float.IsFinite(viewHeight) || viewHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewHeight));
        if (!float.IsFinite(edgeBuffer) || edgeBuffer < 0 || edgeBuffer >= viewHeight / 2f)
            throw new ArgumentOutOfRangeException(nameof(edgeBuffer));
        if (!float.IsFinite(playerHeight) || playerHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(playerHeight));
        if (!float.IsFinite(scoringLead) || scoringLead < 0f
            || 2f * edgeBuffer + scoringLead + playerHeight >= viewHeight)
            throw new ArgumentOutOfRangeException(nameof(scoringLead));
        _viewHeight = viewHeight;
        _edgeBuffer = edgeBuffer;
        _scoringLead = scoringLead;
        _playerHeight = playerHeight;
        _fieldTop = 0;
        _fieldBottom = viewHeight;
        ViewHeight = viewHeight;
    }

    public void SetFieldBounds(float top, float bottom)
    {
        if (!float.IsFinite(top) || !float.IsFinite(bottom) || bottom - top < _viewHeight)
            throw new ArgumentOutOfRangeException(nameof(bottom));
        _fieldTop = top;
        _fieldBottom = bottom;
        Reset();
    }

    public void Reset()
    {
        ViewHeight = _viewHeight;
        Top = Math.Clamp(0f, _fieldTop, _fieldBottom - ViewHeight);
    }

    // Any number of focus points can participate. Widen immediately when needed
    // so none disappear, and narrow gradually as they come together.
    public void FrameTargets(IReadOnlyList<Vector2> targets, float deltaTime,
        bool immediate = false)
    {
        if (targets.Count == 0) throw new ArgumentException(
            "Camera framing needs at least one target.", nameof(targets));
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        float minimum = float.PositiveInfinity;
        float maximum = float.NegativeInfinity;
        foreach (Vector2 target in targets)
        {
            if (!float.IsFinite(target.X) || !float.IsFinite(target.Y))
                throw new ArgumentOutOfRangeException(nameof(targets));
            minimum = Math.Min(minimum, target.Y);
            maximum = Math.Max(maximum, target.Y);
        }

        float upper = minimum - _playerHeight - FramingMargin;
        float lower = maximum + FramingMargin;
        float desired = Math.Clamp(lower - upper, _viewHeight,
            _fieldBottom - _fieldTop);
        if (immediate || desired > ViewHeight)
            ViewHeight = desired;
        else
            ViewHeight = Math.Max(desired,
                ViewHeight - ZoomInUnitsPerSecond * deltaTime);

        float minimumTop = lower - ViewHeight;
        float maximumTop = upper;
        Top = minimumTop > maximumTop
            ? (minimumTop + maximumTop) / 2f
            : Math.Clamp(Top, minimumTop, maximumTop);
        Top = Math.Clamp(Top, _fieldTop, _fieldBottom - ViewHeight);
    }

    public void RestoreDefaultView(float deltaTime)
    {
        if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        ViewHeight = Math.Max(_viewHeight,
            ViewHeight - ZoomInUnitsPerSecond * deltaTime);
        Top = Math.Clamp(Top, _fieldTop, _fieldBottom - ViewHeight);
    }

    public void CenterOn(float worldY)
    {
        if (!float.IsFinite(worldY))
            throw new ArgumentOutOfRangeException(nameof(worldY));
        Top = Math.Clamp(worldY - ViewHeight / 2f,
            _fieldTop, _fieldBottom - ViewHeight);
    }

    public void Follow(float playerY, int scoringDirection = 0,
        bool movingTowardScore = false)
    {
        if (!float.IsFinite(playerY)) throw new ArgumentOutOfRangeException(nameof(playerY));
        if (scoringDirection is < -1 or > 1)
            throw new ArgumentOutOfRangeException(nameof(scoringDirection));
        float topBuffer = _edgeBuffer
            + (movingTowardScore && scoringDirection < 0 ? _scoringLead : 0f);
        float bottomBuffer = _edgeBuffer
            + (movingTowardScore && scoringDirection > 0 ? _scoringLead : 0f);
        float screenY = playerY - Top;
        if (screenY - _playerHeight < topBuffer)
            Top = playerY - _playerHeight - topBuffer;
        else if (screenY > ViewHeight - bottomBuffer)
            Top = playerY - (ViewHeight - bottomBuffer);
        Top = Math.Clamp(Top, _fieldTop, _fieldBottom - ViewHeight);
    }
}
