using System.Numerics;
using Raylib_cs;
using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal sealed class CoinFlipArtwork : IDisposable
{
    private Texture2D _heads;
    private Texture2D _tails;

    public CoinFlipArtwork()
    {
        try
        {
            _heads = Load("Coin", "football_coin_heads.png");
            _tails = Load("Coin", "football_coin_tails.png");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static Texture2D Load(string folder, string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            folder, file);
        if (!File.Exists(path))
            throw new FileNotFoundException("Coin flip artwork is missing.", path);
        Texture2D texture = Raylib.LoadTexture(path);
        if (texture.Id == 0 || texture.Height == 0
            || texture.Width % texture.Height != 0)
        {
            if (texture.Id != 0) Raylib.UnloadTexture(texture);
            throw new InvalidDataException(
                $"Coin flip artwork must be square or a horizontal row of square frames: {path}");
        }
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }

    public void Draw(CoinFlip toss)
    {
        Raylib.DrawCircleLines(160, 90, 36f, new Color(237, 218, 174, 200));
        Texture2D coin = toss.VisibleSide == CoinSide.Heads ? _heads : _tails;
        int coinFrames = coin.Width / coin.Height;
        int coinFrame = toss.Result is null ? 0
            : Math.Min(coinFrames - 1,
                (int)(toss.TossElapsed / CoinFlip.TossSeconds * coinFrames));
        float height = toss.Result is null ? 18f
            : 18f + 16f * MathF.Sin(MathF.PI
                * toss.TossElapsed / CoinFlip.TossSeconds);
        DrawFrame(coin, coinFrame, new Vector2(160f, 105f - height), 23f);
    }

    private static void DrawFrame(Texture2D texture, int frame,
        Vector2 feet, float size)
    {
        var source = new Rectangle(frame * texture.Height, 0,
            texture.Height, texture.Height);
        var destination = new Rectangle(feet.X - size / 2f,
            feet.Y - size, size, size);
        Raylib.DrawTexturePro(texture, source, destination, Vector2.Zero, 0f,
            Color.White);
    }

    public void Dispose()
    {
        if (_heads.Id != 0) Raylib.UnloadTexture(_heads);
        if (_tails.Id != 0) Raylib.UnloadTexture(_tails);
        _heads = default;
        _tails = default;
    }
}
