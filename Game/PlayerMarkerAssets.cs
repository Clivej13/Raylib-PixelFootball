using System.Numerics;
using Raylib_cs;

namespace RaylibPixelFootball.Game;

internal sealed class PlayerMarkerAssets : IDisposable
{
    public const int SourceSize = 88;
    public const float ControlledDisplaySize = 11f;
    public const float CarrierDisplaySize = ControlledDisplaySize;
    public const float InnerScaleX = 0.77f;
    public const float InnerScaleY = 0.73f;
    public const float FootOffsetY = 1.5f;
    private Texture2D _cyan;
    private Texture2D _magenta;

    public PlayerMarkerAssets()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", "football_player_control_marker_rotate.png");
        if (!File.Exists(path))
            throw new FileNotFoundException("Player control marker is missing.", path);
        Image source = Raylib.LoadImage(path);
        try
        {
            if (source.Width != SourceSize * MarkerPlayback.FrameCount
                || source.Height != SourceSize)
                throw new InvalidDataException(
                    $"Player marker sheet must be {SourceSize * MarkerPlayback.FrameCount}x{SourceSize}: {path}");

            Image cyan = CreateMarkerImage(source, magenta: false);
            try
            {
                _cyan = Raylib.LoadTextureFromImage(cyan);
                if (_cyan.Id == 0)
                    throw new InvalidDataException($"Could not upload cyan marker: {path}");
                Raylib.SetTextureFilter(_cyan, TextureFilter.Point);
            }
            finally { Raylib.UnloadImage(cyan); }

            Image magenta = CreateMarkerImage(source, magenta: true);
            try
            {
                _magenta = Raylib.LoadTextureFromImage(magenta);
                if (_magenta.Id == 0)
                    throw new InvalidDataException($"Could not upload magenta marker: {path}");
                Raylib.SetTextureFilter(_magenta, TextureFilter.Point);
            }
            finally { Raylib.UnloadImage(magenta); }
        }
        catch
        {
            Dispose();
            throw;
        }
        finally { Raylib.UnloadImage(source); }
    }

    internal static Image CreateMarkerImage(Image source, bool magenta)
    {
        if (source.Width != SourceSize * MarkerPlayback.FrameCount
            || source.Height != SourceSize)
            throw new ArgumentException("Invalid marker sheet size.", nameof(source));
        Image result = Raylib.GenImageColor(source.Width, SourceSize, Color.Blank);
        for (int frame = 0; frame < MarkerPlayback.FrameCount; frame++)
        for (int y = 0; y < SourceSize; y++)
        for (int x = 0; x < SourceSize; x++)
        {
            int frameLeft = frame * SourceSize;
            Color pixel = Raylib.GetImageColor(source, frameLeft + x, y);
            if (pixel.A == 0) continue;
            Color color = magenta
                ? new Color((byte)Math.Max(pixel.R, pixel.G),
                    (byte)Math.Min(pixel.R, pixel.G), pixel.B, pixel.A)
                : pixel;
            const float center = (SourceSize - 1) / 2f;
            int baseX = frameLeft + (magenta
                ? (int)MathF.Round(center + (x - center) * InnerScaleX) : x);
            int baseY = magenta
                ? (int)MathF.Round(center + (y - center) * InnerScaleY) : y;
            // Keep each expanded outline inside its own animation frame.
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int targetX = baseX + ox, targetY = baseY + oy;
                if (targetX < frameLeft || targetX >= frameLeft + SourceSize
                    || (uint)targetY >= SourceSize) continue;
                if (Raylib.GetImageColor(result, targetX, targetY).A < color.A)
                    Raylib.ImageDrawPixel(ref result, targetX, targetY, color);
            }
        }
        return result;
    }

    internal static Vector2 MarkerCenter(Vector2 feet) =>
        feet - new Vector2(0f, FootOffsetY);

    internal static Rectangle Destination(Vector2 center, float size) =>
        new(center.X, center.Y, size, size);

    internal static Rectangle SourceForFrame(int frame)
    {
        if ((uint)frame >= MarkerPlayback.FrameCount)
            throw new ArgumentOutOfRangeException(nameof(frame));
        return new Rectangle(frame * SourceSize, 0f, SourceSize, SourceSize);
    }

    private static void Draw(Texture2D texture, Vector2 center, float size,
        int frame)
    {
        Raylib.DrawTexturePro(texture, SourceForFrame(frame),
            Destination(center, size), new Vector2(size / 2f, size / 2f),
            0f, Color.White);
    }

    public void DrawControlled(Vector2 feet, int frame) =>
        Draw(_cyan, MarkerCenter(feet), ControlledDisplaySize, frame);

    public void DrawCarrier(Vector2 feet, int frame) =>
        Draw(_magenta, MarkerCenter(feet), CarrierDisplaySize, frame);

    public void DrawPair(Vector2 feet, int frame)
    {
        Vector2 center = MarkerCenter(feet);
        Draw(_cyan, center, ControlledDisplaySize, frame);
        Draw(_magenta, center, CarrierDisplaySize, frame);
    }

    public void Dispose()
    {
        if (_cyan.Id != 0) Raylib.UnloadTexture(_cyan);
        if (_magenta.Id != 0) Raylib.UnloadTexture(_magenta);
        _cyan = default;
        _magenta = default;
    }
}
