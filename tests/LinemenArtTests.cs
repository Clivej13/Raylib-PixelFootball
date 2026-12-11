using System.Buffers.Binary;
using Raylib_cs;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class LinemenArtTests
{
    [Theory]
    [InlineData("football_snap_7.png")]
    [InlineData("football_blocking_stance_7.png")]
    [InlineData("football_pass_protection_kick_slide_7.png")]
    public void LinemenSheetsContainTwoHeadingsOfEightFrames(string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "Players", "Linemen", file);
        using var stream = File.OpenRead(path);
        byte[] header = new byte[24];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8]);
        int width = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4));
        int height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4));
        Assert.True(height == 64 && width == height * 8 * 2,
            $"{file} is {width}x{height}; expected two headings of eight frames.");
        Image image = Raylib.LoadImage(path);
        try
        {
            Assert.Equal(width, image.Width);
            Assert.Equal(height, image.Height);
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

    [Fact]
    public void FrameTimingUsesTheSuppliedDurationForEachClip()
    {
        Assert.Equal(0, LinemenSpriteAssets.FrameAt(LinemenAnimation.Snap, 0.129f));
        Assert.Equal(1, LinemenSpriteAssets.FrameAt(LinemenAnimation.Snap, 0.130f));
        Assert.Equal(2, LinemenSpriteAssets.FrameAt(LinemenAnimation.Snap, 0.230f));
        Assert.Equal(7, LinemenSpriteAssets.FrameAt(LinemenAnimation.Snap, 0.710f));
        Assert.Equal(1, LinemenSpriteAssets.FrameAt(
            LinemenAnimation.BlockingStance, 0.120f));
        Assert.Equal(0, LinemenSpriteAssets.FrameAt(
            LinemenAnimation.BlockingStance, 0.820f));
        Assert.Equal(1, LinemenSpriteAssets.FrameAt(
            LinemenAnimation.KickSlide, 0.090f));
        Assert.Equal(0, LinemenSpriteAssets.FrameAt(
            LinemenAnimation.KickSlide, 0.680f));
    }
}
