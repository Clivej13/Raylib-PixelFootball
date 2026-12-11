using System.Numerics;
using Raylib_cs;
using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal sealed class KickoffRoleArtwork : IDisposable
{
    private Texture2D _kick;
    private Texture2D _receive;

    public KickoffRoleArtwork()
    {
        try
        {
            _kick = Load("football_kickoff_kick_icon.png");
            _receive = Load("football_kickoff_receive_icon.png");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static Texture2D Load(string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", file);
        if (!File.Exists(path))
            throw new FileNotFoundException("Kickoff role icon is missing.", path);
        Texture2D texture = Raylib.LoadTexture(path);
        if (texture.Id == 0 || texture.Width <= 0 || texture.Height <= 0)
        {
            if (texture.Id != 0) Raylib.UnloadTexture(texture);
            throw new InvalidDataException($"Kickoff role icon is invalid: {path}");
        }
        Raylib.SetTextureFilter(texture, TextureFilter.Point);
        return texture;
    }

    public void Draw(KickoffUserRole selectedRole)
    {
        int screenWidth = Raylib.GetScreenWidth();
        int screenHeight = Raylib.GetScreenHeight();
        float scale = MathF.Min(screenWidth / 1280f, screenHeight / 720f);
        float cardWidth = MathF.Min(280f * scale, (screenWidth - 48f) / 2f);
        float cardHeight = MathF.Min(300f * scale, screenHeight * 0.48f);
        float gap = MathF.Min(32f * scale, 24f);
        float left = (screenWidth - cardWidth * 2f - gap) / 2f;
        float top = (screenHeight - cardHeight) / 2f;

        string title = "CHOOSE KICK OR RECEIVE";
        int titleSize = Math.Max(20, (int)MathF.Round(30f * scale));
        Raylib.DrawText(title,
            (screenWidth - Raylib.MeasureText(title, titleSize)) / 2,
            (int)MathF.Round(MathF.Max(16f, top - titleSize - 28f * scale)),
            titleSize, Color.White);

        DrawCard(_kick, KickoffUserRole.Kick, left, "KICK", "Aim, kick, cover");
        DrawCard(_receive, KickoffUserRole.Receive, left + cardWidth + gap,
            "RECEIVE", "Field and return");

        string help = "A / D: SWITCH    ENTER: SELECT    ESC: BACK";
        int helpSize = Math.Max(12, (int)MathF.Round(16f * scale));
        Raylib.DrawText(help,
            (screenWidth - Raylib.MeasureText(help, helpSize)) / 2,
            (int)MathF.Round(MathF.Min(screenHeight - helpSize - 12f,
                top + cardHeight + 30f * scale)),
            helpSize, Color.White);

        void DrawCard(Texture2D texture, KickoffUserRole role, float x,
            string label, string detail)
        {
            bool selected = selectedRole == role;
            var bounds = new Rectangle(x, top, cardWidth, cardHeight);
            Raylib.DrawRectangleRec(bounds,
                selected ? new Color(44, 66, 76, 245)
                    : new Color(9, 27, 37, 225));

            int border = Math.Max(2, (int)MathF.Round((selected ? 4f : 2f) * scale));
            Color borderColor = selected ? Color.Yellow : new Color(120, 145, 151, 255);
            Raylib.DrawRectangleLinesEx(bounds, border, borderColor);

            float imageAreaWidth = cardWidth - 28f * scale;
            float imageAreaHeight = cardHeight * 0.66f;
            float imageScale = MathF.Min(imageAreaWidth / texture.Width,
                imageAreaHeight / texture.Height);
            float imageWidth = texture.Width * imageScale;
            float imageHeight = texture.Height * imageScale;
            float imageX = x + (cardWidth - imageWidth) / 2f;
            float imageY = top + 12f * scale
                + (imageAreaHeight - imageHeight) / 2f;
            Raylib.DrawTexturePro(texture,
                new Rectangle(0f, 0f, texture.Width, texture.Height),
                new Rectangle(imageX, imageY, imageWidth, imageHeight),
                Vector2.Zero, 0f,
                selected ? Color.White : new Color(175, 185, 186, 255));

            int labelSize = Math.Max(18, (int)MathF.Round(25f * scale));
            int detailSize = Math.Max(11, (int)MathF.Round(14f * scale));
            Raylib.DrawText(label,
                (int)MathF.Round(x + (cardWidth - Raylib.MeasureText(label, labelSize)) / 2f),
                (int)MathF.Round(top + cardHeight * 0.73f),
                labelSize, selected ? Color.Yellow : Color.White);
            Raylib.DrawText(detail,
                (int)MathF.Round(x + (cardWidth - Raylib.MeasureText(detail, detailSize)) / 2f),
                (int)MathF.Round(top + cardHeight * 0.87f),
                detailSize, Color.White);
        }
    }

    public void Dispose()
    {
        if (_kick.Id != 0) Raylib.UnloadTexture(_kick);
        if (_receive.Id != 0) Raylib.UnloadTexture(_receive);
        _kick = default;
        _receive = default;
    }
}
