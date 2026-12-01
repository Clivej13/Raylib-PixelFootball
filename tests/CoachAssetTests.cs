using System.Buffers.Binary;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class CoachAssetTests
{
    [Theory]
    [InlineData("football_coach_celebrate.png")]
    [InlineData("football_coach_frustrated.png")]
    [InlineData("football_coach_play_call.png")]
    public void CoachClothingRecoloursWithoutChangingSkin(string fileName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "Coaches", fileName);
        Raylib_cs.Image source = Raylib_cs.Raylib.LoadImage(path);
        try
        {
            Raylib_cs.Image frame = Raylib_cs.Raylib.ImageFromImage(source,
                new Raylib_cs.Rectangle(0, 0, 64, 64));
            try
            {
                var baseColour = new Raylib_cs.Color(41, 67, 98, 255);
                var shadow = new Raylib_cs.Color(16, 39, 56, 255);
                var skin = new Raylib_cs.Color(210, 181, 146, 255);
                (int X, int Y) jacketPixel = FindPixel(frame, baseColour);
                (int X, int Y) shadowPixel = FindPixel(frame, shadow);
                (int X, int Y) skinPixel = FindPixel(frame, skin);
                Assert.True(jacketPixel.X >= 0);
                Assert.True(shadowPixel.X >= 0);
                Assert.True(skinPixel.X >= 0);
                for (int palette = 0; palette < TeamKits.Options.Length; palette++)
                {
                    Raylib_cs.Image variant = Raylib_cs.Raylib.ImageCopy(frame);
                    try
                    {
                        var swaps = TeamKits.CoachSwapsFor(palette);
                        foreach (var swap in swaps)
                            Raylib_cs.Raylib.ImageColorReplace(ref variant,
                                swap.Source, swap.Target);
                        Assert.Equal(TeamKits.Options[palette].Main,
                            Raylib_cs.Raylib.GetImageColor(variant,
                                jacketPixel.X, jacketPixel.Y));
                        Assert.Equal(swaps[1].Target,
                            Raylib_cs.Raylib.GetImageColor(variant,
                                shadowPixel.X, shadowPixel.Y));
                        Assert.Equal(skin, Raylib_cs.Raylib.GetImageColor(variant,
                            skinPixel.X, skinPixel.Y));
                    }
                    finally { Raylib_cs.Raylib.UnloadImage(variant); }
                }
            }
            finally { Raylib_cs.Raylib.UnloadImage(frame); }
        }
        finally { Raylib_cs.Raylib.UnloadImage(source); }
    }

    private static (int X, int Y) FindPixel(Raylib_cs.Image image,
        Raylib_cs.Color expected)
    {
        for (int y = 0; y < image.Height; y++)
        for (int x = 0; x < image.Width; x++)
            if (Raylib_cs.Raylib.GetImageColor(image, x, y).Equals(expected))
                return (x, y);
        return (-1, -1);
    }

    [Theory]
    [InlineData("football_coach_celebrate.png")]
    [InlineData("football_coach_frustrated.png")]
    [InlineData("football_coach_play_call.png")]
    public void CoachSheetsContainEightDirectionsOfEightFrames(string fileName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "Coaches", fileName);
        using var stream = File.OpenRead(path);
        byte[] header = new byte[26];
        stream.ReadExactly(header);
        Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, header[..8]);
        Assert.Equal(64 * 64, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(64, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }
}
