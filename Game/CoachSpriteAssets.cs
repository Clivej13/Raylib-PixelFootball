using System.Numerics;
using Raylib_cs;

namespace RaylibPixelFootball.Game;

internal sealed class CoachSpriteAssets : IDisposable
{
    private const int FrameSize = 64;
    private const int FrameCount = 64;
    private readonly Dictionary<CoachAnimation, Texture2D[]> _textures = [];
    private int _homePalette;
    private int _awayPalette;

    public CoachSpriteAssets(string homeColor, string awayColor)
    {
        SetColors(homeColor, awayColor);
        try
        {
            _textures.Add(CoachAnimation.PlayCall, LoadVariants("football_coach_play_call.png"));
            _textures.Add(CoachAnimation.Celebrate, LoadVariants("football_coach_celebrate.png"));
            _textures.Add(CoachAnimation.Frustrated, LoadVariants("football_coach_frustrated.png"));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void SetColors(string homeColor, string awayColor)
    {
        _homePalette = TeamKits.IndexOf(homeColor);
        _awayPalette = TeamKits.IndexOf(awayColor);
    }

    private static Texture2D[] LoadVariants(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites", "Coaches", name);
        if (!File.Exists(path))
            throw new FileNotFoundException("Coach sprite sheet is missing.", path);
        Image source = Raylib.LoadImage(path);
        var textures = new Texture2D[TeamKits.Options.Length];
        try
        {
            if (source.Width != FrameCount * FrameSize || source.Height != FrameSize)
                throw new InvalidDataException(
                    $"{name} must contain 64 frames at 64x64; got {source.Width}x{source.Height}.");
            for (int palette = 0; palette < textures.Length; palette++)
            {
                Image variant = Raylib.ImageCopy(source);
                try
                {
                    foreach (var swap in TeamKits.CoachSwapsFor(palette))
                        Raylib.ImageColorReplace(ref variant, swap.Source, swap.Target);
                    textures[palette] = Raylib.LoadTextureFromImage(variant);
                    if (textures[palette].Id == 0)
                        throw new InvalidDataException($"Could not upload coach sheet: {path}");
                    Raylib.SetTextureFilter(textures[palette], TextureFilter.Point);
                }
                finally
                {
                    Raylib.UnloadImage(variant);
                }
            }
            return textures;
        }
        catch
        {
            foreach (Texture2D texture in textures)
                if (texture.Id != 0) Raylib.UnloadTexture(texture);
            throw;
        }
        finally
        {
            Raylib.UnloadImage(source);
        }
    }

    public void Draw(CoachCrew.Coach coach, Vector2 position, float displaySize = 12f)
    {
        int palette = coach.Team == TeamId.Home ? _homePalette : _awayPalette;
        Texture2D texture = _textures[coach.Animation][palette];
        Raylib.DrawTexturePro(texture,
            new Rectangle(coach.SheetFrame * FrameSize, 0, FrameSize, FrameSize),
            new Rectangle(position.X - displaySize / 2f, position.Y - displaySize,
                displaySize, displaySize),
            Vector2.Zero, 0f, Color.White);
    }

    public void Dispose()
    {
        foreach (Texture2D[] variants in _textures.Values)
            foreach (Texture2D texture in variants)
                if (texture.Id != 0) Raylib.UnloadTexture(texture);
        _textures.Clear();
    }
}
