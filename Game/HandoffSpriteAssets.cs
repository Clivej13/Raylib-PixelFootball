using System.Numerics;
using RaylibGameFramework.TwoD;

namespace RaylibPixelFootball.Game;

internal enum HandoffRole { Quarterback, RunningBack }

// Native-resolution handoff strips use the same kit palettes as other players.
internal sealed class HandoffSpriteAssets : IDisposable
{
    public const int FrameSize = 64;
    public const int FrameCount = 16;
    private static readonly SpriteSheetLayout Layout = new(
        frameSize: FrameSize, sourceScale: 1,
        framesPerAnimation: FrameCount, animationCount: 1);
    private SpriteSheet? _quarterback;
    private SpriteSheet? _runningBack;
    private int _homePalette;
    private int _awayPalette;

    public HandoffSpriteAssets(IReadOnlyList<IReadOnlyList<ColorSwap>> palettes)
    {
        try
        {
            _quarterback = new SpriteSheet(
                Path.Combine("Assets", "Sprites", "Players", "QB",
                    "football_qb_handoff.png"), Layout, palettes);
            _runningBack = new SpriteSheet(
                Path.Combine("Assets", "Sprites", "Players", "RunningBack",
                    "football_rb_handoff.png"), Layout, palettes);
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

    public void Draw(HandoffRole role, TeamId team, int frame,
        Vector2 feet, int displaySize)
    {
        if ((uint)frame >= FrameCount)
            throw new ArgumentOutOfRangeException(nameof(frame));
        SpriteSheet sheet = role == HandoffRole.Quarterback
            ? _quarterback ?? throw new ObjectDisposedException(nameof(HandoffSpriteAssets))
            : _runningBack ?? throw new ObjectDisposedException(nameof(HandoffSpriteAssets));
        int palette = team == TeamId.Home ? _homePalette : _awayPalette;
        sheet.Draw(palette, 0, frame, feet, displaySize);
    }

    public void Dispose()
    {
        _quarterback?.Dispose();
        _runningBack?.Dispose();
        _quarterback = null;
        _runningBack = null;
    }
}
