using System.Numerics;
using Raylib_cs;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class PlayerMarkerAssetTests
{
    [Fact]
    public void MagentaOvalTouchesInsideCyanOvalWithoutCoveringIt()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", "football_player_control_marker_rotate.png");
        Assert.True(File.Exists(path));
        Image source = Raylib.LoadImage(path);
        try
        {
            Assert.Equal(PlayerMarkerAssets.SourceSize * MarkerPlayback.FrameCount,
                source.Width);
            Assert.Equal(PlayerMarkerAssets.SourceSize, source.Height);
            Image cyan = PlayerMarkerAssets.CreateMarkerImage(source, magenta: false);
            Image magenta = PlayerMarkerAssets.CreateMarkerImage(source, magenta: true);
            try
            {
                int sourcePixels = 0, cyanPixels = 0, magentaPixels = 0;
                bool touching = false, overlapping = false, pinkColor = false;
                int left = PlayerMarkerAssets.SourceSize, right = -1,
                    top = source.Height, bottom = -1;
                for (int y = 0; y < source.Height; y++)
                for (int x = 0; x < PlayerMarkerAssets.SourceSize; x++)
                {
                    if (Raylib.GetImageColor(source, x, y).A > 0) sourcePixels++;
                    Color cyanPixel = Raylib.GetImageColor(cyan, x, y);
                    if (cyanPixel.A > 0)
                    {
                        cyanPixels++;
                        left = Math.Min(left, x);
                        right = Math.Max(right, x);
                        top = Math.Min(top, y);
                        bottom = Math.Max(bottom, y);
                    }
                    Color magentaPixel = Raylib.GetImageColor(magenta, x, y);
                    if (magentaPixel.A == 0) continue;
                    magentaPixels++;
                    pinkColor |= magentaPixel.R > magentaPixel.G;
                    for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int px = x + ox, py = y + oy;
                        if ((uint)px >= PlayerMarkerAssets.SourceSize
                            || (uint)py >= source.Height) continue;
                        if (Raylib.GetImageColor(cyan, px, py).A == 0) continue;
                        if (ox == 0 && oy == 0) overlapping = true;
                        else touching = true;
                    }
                }
                Assert.True(cyanPixels > sourcePixels);
                Assert.True(magentaPixels > 0);
                Assert.True(pinkColor);
                Assert.True(right - left > bottom - top);
                Assert.False(overlapping);
                Assert.True(touching);
            }
            finally
            {
                Raylib.UnloadImage(cyan);
                Raylib.UnloadImage(magenta);
            }
        }
        finally { Raylib.UnloadImage(source); }
    }

    [Fact]
    public void AnimatedPlayerMarkerFramesAreAllVisible()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", "football_player_control_marker_rotate.png");
        Image sheet = Raylib.LoadImage(path);
        try
        {
            Assert.Equal(PlayerMarkerAssets.SourceSize * MarkerPlayback.FrameCount,
                sheet.Width);
            Assert.Equal(PlayerMarkerAssets.SourceSize, sheet.Height);
            for (int frame = 0; frame < MarkerPlayback.FrameCount; frame++)
            {
                Rectangle source = PlayerMarkerAssets.SourceForFrame(frame);
                Assert.Equal(frame * PlayerMarkerAssets.SourceSize, source.X);
                bool visible = false;
                for (int y = 0; y < PlayerMarkerAssets.SourceSize && !visible; y++)
                for (int x = (int)source.X; x < source.X + source.Width; x++)
                    if (Raylib.GetImageColor(sheet, x, y).A > 0)
                    {
                        visible = true;
                        break;
                    }
                Assert.True(visible, $"Player marker frame {frame} is empty.");
            }
        }
        finally { Raylib.UnloadImage(sheet); }
    }

    [Fact]
    public void CyanAndMagentaStaySeparateInEveryAnimationFrame()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", "football_player_control_marker_rotate.png");
        Image sheet = Raylib.LoadImage(path);
        try
        {
            Image cyan = PlayerMarkerAssets.CreateMarkerImage(sheet, magenta: false);
            Image magenta = PlayerMarkerAssets.CreateMarkerImage(sheet, magenta: true);
            try
            {
                for (int frame = 0; frame < MarkerPlayback.FrameCount; frame++)
                {
                    int left = frame * PlayerMarkerAssets.SourceSize;
                    bool cyanVisible = false, magentaVisible = false;
                    for (int y = 0; y < PlayerMarkerAssets.SourceSize; y++)
                    for (int x = left; x < left + PlayerMarkerAssets.SourceSize; x++)
                    {
                        bool outer = Raylib.GetImageColor(cyan, x, y).A > 0;
                        bool inner = Raylib.GetImageColor(magenta, x, y).A > 0;
                        cyanVisible |= outer;
                        magentaVisible |= inner;
                        Assert.False(outer && inner,
                            $"Marker rings overlap in frame {frame} at {x - left},{y}.");
                    }
                    Assert.True(cyanVisible && magentaVisible);
                }
            }
            finally
            {
                Raylib.UnloadImage(cyan);
                Raylib.UnloadImage(magenta);
            }
        }
        finally { Raylib.UnloadImage(sheet); }
    }

    [Fact]
    public void BothOvalsShareTheFootCenterAndPixelScale()
    {
        Vector2 feet = new(137f, 82f);
        Vector2 center = PlayerMarkerAssets.MarkerCenter(feet);
        Assert.Equal(feet.X, center.X);
        Assert.Equal(feet.Y - PlayerMarkerAssets.FootOffsetY, center.Y);
        Assert.Equal(PlayerMarkerAssets.ControlledDisplaySize,
            PlayerMarkerAssets.CarrierDisplaySize);
        Assert.Equal(PlayerMarkerAssets.SourceSize / 8f,
            PlayerMarkerAssets.ControlledDisplaySize);
        Rectangle cyanDestination = PlayerMarkerAssets.Destination(center,
            PlayerMarkerAssets.ControlledDisplaySize);
        Rectangle magentaDestination = PlayerMarkerAssets.Destination(center,
            PlayerMarkerAssets.CarrierDisplaySize);
        Assert.Equal(cyanDestination, magentaDestination);
    }
}
