using System.Numerics;
using Raylib_cs;

namespace RaylibPixelFootball.Game;

internal sealed class KickoffControlArtwork : IDisposable
{
    public const int MeterWidth = 112;
    public const int MeterHeight = 28;
    public const int ArrowWidth = 33;
    public const int ArrowHeight = 48;
    private Texture2D _meter;
    private Texture2D _arrow;

    public KickoffControlArtwork()
    {
        try
        {
            _meter = Load("football_kickoff_meter.png", MeterWidth, MeterHeight);
            _arrow = Load("football_kick_direction_arrow.png", ArrowWidth, ArrowHeight);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static Texture2D Load(string file, int width, int height)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", file);
        if (!File.Exists(path))
            throw new FileNotFoundException("Kickoff control art is missing.", path);
        Texture2D texture = Raylib.LoadTexture(path);
        if (texture.Id == 0 || texture.Width != width || texture.Height != height)
        {
            if (texture.Id != 0) Raylib.UnloadTexture(texture);
            throw new InvalidDataException(
                $"Kickoff art must be {width}x{height}: {path}");
        }
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }

    public void DrawArrow(Vector2 ballPosition, float direction)
    {
        const float width = 17f;
        const float height = 25f;
        Raylib.DrawTexturePro(_arrow,
            new Rectangle(0f, 0f, ArrowWidth, ArrowHeight),
            new Rectangle(ballPosition.X, ballPosition.Y - 5f, width, height),
            new Vector2(width / 2f, height),
            direction * 45f, Color.White);
    }

    public void DrawMeter(float power, float direction)
    {
        float scale = Math.Clamp(MathF.Min(Raylib.GetScreenWidth() / 640f,
            Raylib.GetScreenHeight() / 360f), 1f, 3f);
        float width = MeterWidth * scale;
        float height = MeterHeight * scale;
        float x = (Raylib.GetScreenWidth() - width) / 2f;
        float y = Raylib.GetScreenHeight() - height - 52f;
        Raylib.DrawTexturePro(_meter,
            new Rectangle(0f, 0f, MeterWidth, MeterHeight),
            new Rectangle(x, y, width, height), Vector2.Zero, 0f, Color.White);
        float markerX = x + (8f + Math.Clamp(power, 0f, 1f) * 96f) * scale;
        Raylib.DrawRectangle((int)MathF.Round(markerX - scale),
            (int)MathF.Round(y + 6f * scale), Math.Max(2, (int)MathF.Round(2f * scale)),
            Math.Max(4, (int)MathF.Round(16f * scale)), Color.White);
        string label = $"A/D OR STICK: AIM {direction * 45f:+0;-0;0} DEG    K/RT: KICK";
        int fontSize = Math.Max(12, (int)MathF.Round(9f * scale));
        Raylib.DrawText(label,
            (Raylib.GetScreenWidth() - Raylib.MeasureText(label, fontSize)) / 2,
            (int)MathF.Round(y - fontSize - 4f), fontSize, Color.White);
    }

    public void Dispose()
    {
        if (_meter.Id != 0) Raylib.UnloadTexture(_meter);
        if (_arrow.Id != 0) Raylib.UnloadTexture(_arrow);
        _meter = default;
        _arrow = default;
    }
}
