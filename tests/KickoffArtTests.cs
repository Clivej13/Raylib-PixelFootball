using System.Buffers.Binary;
using Raylib_cs;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class KickoffArtTests
{
    [Theory]
    [InlineData("football_kickoff_kick_icon.png")]
    [InlineData("football_kickoff_receive_icon.png")]
    public void RoleIconsContainVisiblePixels(string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", file);
        Image image = Raylib.LoadImage(path);
        try
        {
            Assert.True(image.Width > 0 && image.Height > 0);
            bool visible = false;
            for (int y = 0; y < image.Height && !visible; y++)
            for (int x = 0; x < image.Width; x++)
                if (Raylib.GetImageColor(image, x, y).A > 0)
                {
                    visible = true;
                    break;
                }
            Assert.True(visible);
        }
        finally { Raylib.UnloadImage(image); }
    }

    [Theory]
    [InlineData("UI/football_kickoff_meter.png", 112, 28)]
    [InlineData("UI/football_kick_direction_arrow.png", 33, 48)]
    [InlineData("Players/QB/football_qb_handoff.png", 1024, 64)]
    [InlineData("Players/RunningBack/football_rb_handoff.png", 1024, 64)]
    public void SuppliedArtHasTheRequiredFrameLayout(
        string relative, int expectedWidth, int expectedHeight)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            relative.Replace('/', Path.DirectorySeparatorChar));
        using var stream = File.OpenRead(path);
        byte[] header = new byte[26];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8]);
        Assert.Equal(expectedWidth,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(expectedHeight,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
        Assert.Equal(8, header[24]);
        Assert.Equal(6, header[25]);
        Image image = Raylib.LoadImage(path);
        try
        {
            Assert.Equal(expectedWidth, image.Width);
            Assert.Equal(expectedHeight, image.Height);
            bool hasVisiblePixel = false;
            for (int y = 0; y < image.Height && !hasVisiblePixel; y++)
            for (int x = 0; x < image.Width; x++)
                if (Raylib.GetImageColor(image, x, y).A > 0)
                {
                    hasVisiblePixel = true;
                    break;
                }
            Assert.True(hasVisiblePixel);
        }
        finally { Raylib.UnloadImage(image); }
    }
}
