using System.Numerics;
using Raylib_cs;
using RaylibGameFramework.TwoD;

namespace RaylibPixelFootball.Game;

internal enum LinemenAnimation { Snap, BlockingStance, KickSlide }

internal sealed class LinemenSpriteAssets : IDisposable
{
    private const int FrameSize = 64;
    private const int FramesPerHeading = 8;
    private const int Headings = 2;
    private static readonly int[] SnapDurations = [130, 100, 80, 60, 60, 80, 90, 110];
    private static readonly int[] StanceDurations = [120, 100, 90, 100, 120, 100, 90, 100];
    private static readonly int[] KickSlideDurations = [90, 80, 70, 80, 90, 80, 80, 110];
    private readonly Dictionary<LinemenAnimation, SpriteSheet> _sheets = [];
    private int _homePalette;
    private int _awayPalette;

    public LinemenSpriteAssets(
        IReadOnlyList<IReadOnlyList<ColorSwap>> palettes)
    {
        try
        {
            Load(LinemenAnimation.Snap, "football_snap_7.png", palettes);
            Load(LinemenAnimation.BlockingStance,
                "football_blocking_stance_7.png", palettes);
            Load(LinemenAnimation.KickSlide,
                "football_pass_protection_kick_slide_7.png", palettes);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void SetColors(int homePalette, int awayPalette)
    {
        _homePalette = homePalette;
        _awayPalette = awayPalette;
    }

    private void Load(LinemenAnimation kind, string file,
        IReadOnlyList<IReadOnlyList<ColorSwap>> palettes)
    {
        string relative = Path.Combine("Assets", "Sprites", "Players",
            "Linemen", file);
        string path = Path.Combine(AppContext.BaseDirectory, relative);
        if (!File.Exists(path))
            throw new FileNotFoundException("Linemen artwork is missing.", path);
        Image image = Raylib.LoadImage(path);
        int width;
        int height;
        try
        {
            width = image.Width;
            height = image.Height;
        }
        finally { Raylib.UnloadImage(image); }
        if (height <= 0 || height % FrameSize != 0
            || width != height * FramesPerHeading * Headings)
            throw new InvalidDataException(
                $"Linemen art must have two headings of eight square frames: {path} ({width}x{height}).");
        var layout = new SpriteSheetLayout(FrameSize,
            height / FrameSize, FramesPerHeading, Headings);
        _sheets.Add(kind, new SpriteSheet(relative, layout, palettes));
    }

    public void Draw(LinemenAnimation kind, TeamId team, int heading,
        float elapsedSeconds, Vector2 feet, int displaySize)
    {
        int palette = team == TeamId.Home ? _homePalette : _awayPalette;
        int sheetHeading = heading switch
        {
            0 or 1 or 7 => 0,
            3 or 4 or 5 => 1,
            2 or 6 => team == TeamId.Home ? 0 : 1,
            _ => throw new ArgumentOutOfRangeException(nameof(heading))
        };
        _sheets[kind].Draw(palette, sheetHeading,
            FrameAt(kind, elapsedSeconds), feet, displaySize);
    }

    public static int FrameAt(LinemenAnimation kind, float elapsedSeconds)
    {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        int[] durations = kind switch
        {
            LinemenAnimation.Snap => SnapDurations,
            LinemenAnimation.BlockingStance => StanceDurations,
            LinemenAnimation.KickSlide => KickSlideDurations,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        int elapsedMs = (int)MathF.Floor(elapsedSeconds * 1000f);
        int totalMs = durations.Sum();
        if (kind == LinemenAnimation.Snap)
            elapsedMs = Math.Min(elapsedMs, totalMs - 1);
        else elapsedMs %= totalMs;
        for (int frame = 0; frame < durations.Length; frame++)
        {
            if (elapsedMs < durations[frame]) return frame;
            elapsedMs -= durations[frame];
        }
        return durations.Length - 1;
    }

    public void Dispose()
    {
        foreach (SpriteSheet sheet in _sheets.Values)
            sheet.Dispose();
        _sheets.Clear();
    }
}
