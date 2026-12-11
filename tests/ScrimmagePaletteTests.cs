using Raylib_cs;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class ScrimmagePaletteTests
{
    [Theory]
    [InlineData("Players/QB/football_qb_handoff.png")]
    [InlineData("Players/RunningBack/football_rb_handoff.png")]
    [InlineData("Players/Linemen/football_snap_7.png")]
    [InlineData("Players/Linemen/football_blocking_stance_7.png")]
    [InlineData("Players/Linemen/football_pass_protection_kick_slide_7.png")]
    public void ScrimmageArtContainsTheShirtColoursUsedByKitSwaps(
        string relative)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            relative.Replace('/', Path.DirectorySeparatorChar));
        Image image = Raylib.LoadImage(path);
        try
        {
            Color[] sources = TeamKits.SwapsFor(0)
                .Select(swap => swap.Source).ToArray();
            int matches = 0;
            for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (sources.Contains(Raylib.GetImageColor(image, x, y)))
                    matches++;
            Assert.True(matches > 0,
                $"{relative} has no shirt pixels matching the kit palette.");
        }
        finally { Raylib.UnloadImage(image); }
    }
}
