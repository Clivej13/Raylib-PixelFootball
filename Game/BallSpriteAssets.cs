using System.Numerics;
using Raylib_cs;

namespace RaylibPixelFootball.Game;

internal sealed class BallSpriteAssets : IDisposable
{
    public const int FrameSize = 32;
    public const int FrameCount = 40;
    public const float DisplaySize = 6f;
    public const int MarkerFrameSize = 64;
    private Texture2D _texture;
    private Texture2D _landingMarker;
    private readonly Rectangle[] _markerSources = new Rectangle[MarkerPlayback.FrameCount];

    public BallSpriteAssets()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites", "Ball",
            "football_ball_animations.png");
        if (!File.Exists(path))
            throw new FileNotFoundException("Ball animation sheet is missing.", path);
        Image image = Raylib.LoadImage(path);
        try
        {
            if (image.Width != FrameSize * FrameCount || image.Height != FrameSize)
                throw new InvalidDataException(
                    $"Ball sheet must be {FrameSize * FrameCount}x{FrameSize}; got {image.Width}x{image.Height}.");
            _texture = Raylib.LoadTextureFromImage(image);
            if (_texture.Id == 0)
                throw new InvalidDataException($"Could not upload ball sheet: {path}");
            Raylib.SetTextureFilter(_texture, TextureFilter.Point);
        }
        finally
        {
            Raylib.UnloadImage(image);
        }

        string markerPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "Ball", "football_landing_marker_rotate.png");
        try
        {
            if (!File.Exists(markerPath))
                throw new FileNotFoundException("Ball landing marker is missing.", markerPath);
            Image markerImage = Raylib.LoadImage(markerPath);
            try
            {
                if (markerImage.Width != MarkerFrameSize * MarkerPlayback.FrameCount
                    || markerImage.Height != MarkerFrameSize)
                    throw new InvalidDataException(
                        $"Landing marker sheet must be {MarkerFrameSize * MarkerPlayback.FrameCount}x{MarkerFrameSize}: {markerPath}");
                for (int frame = 0; frame < _markerSources.Length; frame++)
                    _markerSources[frame] = MarkerFrameBounds(markerImage, frame);
                _landingMarker = Raylib.LoadTextureFromImage(markerImage);
                if (_landingMarker.Id == 0)
                    throw new InvalidDataException($"Could not load landing marker: {markerPath}");
                Raylib.SetTextureFilter(_landingMarker, TextureFilter.Point);
            }
            finally
            {
                Raylib.UnloadImage(markerImage);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal static Rectangle VisibleBounds(Image image)
    {
        int left = image.Width, top = image.Height, right = -1, bottom = -1;
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
            if (Raylib.GetImageColor(image, x, y).A > 0)
            {
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x);
                bottom = Math.Max(bottom, y);
            }
        if (right < left || bottom < top)
            throw new InvalidDataException("Ball landing marker has no visible pixels.");
        return new Rectangle(left, top, right - left + 1, bottom - top + 1);
    }

    internal static Rectangle MarkerFrameBounds(Image sheet, int frame)
    {
        if (sheet.Width != MarkerFrameSize * MarkerPlayback.FrameCount
            || sheet.Height != MarkerFrameSize
            || (uint)frame >= MarkerPlayback.FrameCount)
            throw new ArgumentOutOfRangeException(nameof(frame));
        Image cropped = Raylib.ImageFromImage(sheet,
            new Rectangle(frame * MarkerFrameSize, 0,
                MarkerFrameSize, MarkerFrameSize));
        try
        {
            Rectangle visible = VisibleBounds(cropped);
            return new Rectangle(frame * MarkerFrameSize + visible.X,
                visible.Y, visible.Width, visible.Height);
        }
        finally { Raylib.UnloadImage(cropped); }
    }

    internal static Rectangle MarkerDestination(Rectangle visibleBounds,
        Vector2 center, float size)
    {
        if (!float.IsFinite(size) || size <= 0f)
            throw new ArgumentOutOfRangeException(nameof(size));
        float scale = size / Math.Max(visibleBounds.Width, visibleBounds.Height);
        float width = visibleBounds.Width * scale;
        float height = visibleBounds.Height * scale;
        return new Rectangle(center.X - width / 2f, center.Y - height / 2f,
            width, height);
    }

    public void DrawLandingMarker(Vector2 position, float size, int frame)
    {
        if ((uint)frame >= _markerSources.Length)
            throw new ArgumentOutOfRangeException(nameof(frame));
        Rectangle source = _markerSources[frame];
        Rectangle destination = MarkerDestination(source, position, size);
        Raylib.DrawTexturePro(_landingMarker, source, destination,
            Vector2.Zero, 0f, Color.White);
    }

    public static Vector2 VisualCenter(Vector2 position) =>
        position - new Vector2(0f, DisplaySize / 2f);

    public void Draw(Vector2 position, int frame) => Draw(position, frame, DisplaySize);

    public void Draw(Vector2 position, int frame, float displaySize)
    {
        if ((uint)frame >= FrameCount) throw new ArgumentOutOfRangeException(nameof(frame));
        if (!float.IsFinite(displaySize) || displaySize <= 0f)
            throw new ArgumentOutOfRangeException(nameof(displaySize));
        Raylib.DrawTexturePro(_texture,
            new Rectangle(frame * FrameSize, 0, FrameSize, FrameSize),
            new Rectangle(position.X - displaySize / 2f, position.Y - displaySize,
                displaySize, displaySize),
            Vector2.Zero, 0, Color.White);
    }

    public void Dispose()
    {
        if (_texture.Id != 0) Raylib.UnloadTexture(_texture);
        if (_landingMarker.Id != 0) Raylib.UnloadTexture(_landingMarker);
        _texture = default;
        _landingMarker = default;
    }
}
