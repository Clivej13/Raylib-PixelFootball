using System.Numerics;
using Raylib_cs;

namespace RaylibPixelFootball.Game;

internal sealed class RefereeSpriteAssets : IDisposable
{
    private const int CallFrameCount = 24;
    private const int RunFrameCount = 64;
    private const int IdleFrameCount = 64;
    private Texture2D _callsTexture;
    private Texture2D _runTexture;
    private Texture2D _idleTexture;

    public RefereeSpriteAssets()
    {
        try
        {
            _callsTexture = LoadSheet("football_referee_calls.png", CallFrameCount);
            _runTexture = LoadSheet("football_referee_run.png", RunFrameCount);
            _idleTexture = LoadSheet("football_referee_idle.png", IdleFrameCount);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static Texture2D LoadSheet(string fileName, int frameCount)
    {
        string path = Path.Combine(AppContext.BaseDirectory,
            "Assets", "Sprites", "Officials", fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException("Referee sprite sheet is missing.", path);
        Image image = Raylib.LoadImage(path);
        try
        {
            int expectedWidth = frameCount * RefereeCrew.FrameSize;
            if (image.Width != expectedWidth
                || image.Height != RefereeCrew.FrameSize)
                throw new InvalidDataException(
                    $"{fileName} must be {expectedWidth}x{RefereeCrew.FrameSize}; got {image.Width}x{image.Height}.");
            Texture2D texture = Raylib.LoadTextureFromImage(image);
            if (texture.Id == 0)
                throw new InvalidDataException($"Could not upload referee sprite sheet: {path}");
            Raylib.SetTextureFilter(texture, TextureFilter.Point);
            return texture;
        }
        finally
        {
            Raylib.UnloadImage(image);
        }
    }

    public void Draw(RefereeCrew.Official official) =>
        DrawAt(official, official.Position, RefereeCrew.DisplaySize);

    public void DrawAt(RefereeCrew.Official official, Vector2 feet,
        float displaySize)
    {
        Texture2D texture;
        int frame;
        if (official.Call is not null)
        {
            texture = _callsTexture;
            frame = official.CallSheetFrame;
        }
        else if (official.IsRunning)
        {
            texture = _runTexture;
            frame = official.RunSheetFrame;
        }
        else
        {
            texture = _idleTexture;
            frame = official.IdleSheetFrame;
        }
        var source = new Rectangle(frame * RefereeCrew.FrameSize,
            0, RefereeCrew.FrameSize, RefereeCrew.FrameSize);
        var destination = new Rectangle(feet.X - displaySize / 2f,
            feet.Y - displaySize, displaySize, displaySize);
        Raylib.DrawTexturePro(texture, source, destination, Vector2.Zero, 0f, Color.White);
    }

    public void Dispose()
    {
        if (_idleTexture.Id != 0) Raylib.UnloadTexture(_idleTexture);
        if (_runTexture.Id != 0) Raylib.UnloadTexture(_runTexture);
        if (_callsTexture.Id != 0) Raylib.UnloadTexture(_callsTexture);
        _idleTexture = default;
        _runTexture = default;
        _callsTexture = default;
    }
}
