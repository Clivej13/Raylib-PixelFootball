using System.Numerics;
using Raylib_cs;
using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal sealed class PlaySelectionArtwork : IDisposable
{
    public const int SourceWidth = 512;
    public const int SourceHeight = 288;
    private Texture2D _backdrop;

    public PlaySelectionArtwork()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", "football_play_select_backdrop.png");
        if (!File.Exists(path))
            throw new FileNotFoundException("Play selection backdrop is missing.", path);
        _backdrop = Raylib.LoadTexture(path);
        if (_backdrop.Id == 0 || _backdrop.Width != SourceWidth
            || _backdrop.Height != SourceHeight)
        {
            Dispose();
            throw new InvalidDataException(
                $"Play selection backdrop must be {SourceWidth}x{SourceHeight}: {path}");
        }
        Raylib.SetTextureFilter(_backdrop, TextureFilter.Point);
    }

    public void Draw(PlaySelection selection)
    {
        float scale = MathF.Min(Raylib.GetScreenWidth() / (float)SourceWidth,
            Raylib.GetScreenHeight() / (float)SourceHeight);
        float left = (Raylib.GetScreenWidth() - SourceWidth * scale) / 2f;
        float top = (Raylib.GetScreenHeight() - SourceHeight * scale) / 2f;
        Raylib.DrawTexturePro(_backdrop,
            new Rectangle(0, 0, SourceWidth, SourceHeight),
            new Rectangle(left, top, SourceWidth * scale, SourceHeight * scale),
            Vector2.Zero, 0f, Color.White);

        Color ink = new(31, 46, 66, 255);
        Color accent = new(178, 62, 50, 255);
        DrawText("KICK RETURN", 37, 9, 13, ink);
        DrawText("ENTER TO START", 385, 13, 8, accent);

        for (int index = 0; index < selection.Choices.Count; index++)
        {
            int column = index % PlaySelection.Columns;
            int row = index / PlaySelection.Columns;
            float x = 37 + column * 152;
            float y = 44 + row * 74;
            PlaySlot choice = selection.Choices[index];
            bool selected = index == selection.SelectedIndex;
            if (selected)
            {
                Raylib.DrawRectangle(
                    (int)(left + (x + 2) * scale),
                    (int)(top + (y + 2) * scale),
                    (int)(148 * scale), (int)(69 * scale),
                    new Color(196, 91, 65, 40));
                DrawOutline(x + 2, y + 2, 148, 69, accent);
            }
            if (choice.Play is { } play)
            {
                DrawFormation(play, x, y);
                DrawCentered(choice.Name, x + 76, y + 53, 10, ink);
            }
        }
        DrawText("WASD/ARROWS: MOVE    ENTER: SELECT    ESC: BACK", 40, 272, 8, ink);
        return;

        void DrawText(string value, float x, float y, int size, Color color)
        {
            int fontSize = Math.Max(10, (int)MathF.Round(size * scale));
            Raylib.DrawText(value, (int)MathF.Round(left + x * scale),
                (int)MathF.Round(top + y * scale), fontSize, color);
        }

        void DrawCentered(string value, float centerX, float y, int size, Color color)
        {
            int fontSize = Math.Max(10, (int)MathF.Round(size * scale));
            int width = Raylib.MeasureText(value, fontSize);
            Raylib.DrawText(value,
                (int)MathF.Round(left + centerX * scale - width / 2f),
                (int)MathF.Round(top + y * scale), fontSize, color);
        }

        void DrawFormation(KickReturnPlay play, float x, float y)
        {
            const float panelWidth = 132f;
            const float panelHeight = 45f;
            Vector2 Point(float localX, float localY) => new(
                left + (x + localX) * scale,
                top + (y + localY) * scale);
            void Line(Vector2 from, Vector2 to, float thickness, Color color) =>
                Raylib.DrawLineEx(from, to, Math.Max(1f, thickness * scale), color);

            Vector2 panel = Point(10f, 3f);
            Raylib.DrawRectangle((int)MathF.Round(panel.X),
                (int)MathF.Round(panel.Y),
                (int)MathF.Round(panelWidth * scale),
                (int)MathF.Round(panelHeight * scale),
                new Color(231, 240, 223, 255));
            Color fieldLine = new(162, 193, 157, 255);
            foreach (float yard in new[] { 10f, 27f, 42f })
                Line(Point(11f, yard), Point(141f, yard), 0.5f, fieldLine);

            // Positions and assignments come from this card's play JSON.
            // Only the return team is shown: blockers ahead of its returners.
            const float minFieldX = 48f;
            const float fieldWidth = 224f;
            float MarkerX(int index) =>
                20f + (play.Spawn(index).X - minFieldX) / fieldWidth * 112f;
            Color route = new(197, 120, 35, 255);
            foreach (int index in play.Returners)
            {
                float startX = MarkerX(index);
                Line(Point(startX, 31f), Point(76f, 26f), 0.8f, route);
            }
            Line(Point(76f, 26f), Point(76f, 13f), 0.8f, route);
            Line(Point(76f, 13f), Point(73f, 17f), 0.8f, route);
            Line(Point(76f, 13f), Point(79f, 17f), 0.8f, route);

            Color blocker = new(39, 80, 139, 255);
            for (int index = 11; index < FieldPopulation.FieldCount; index++)
            {
                if (play.Assignment(index) != KickReturnAssignment.Blocker) continue;
                float markerX = MarkerX(index);
                Line(Point(markerX - 2f, 18f), Point(markerX + 2f, 22f),
                    1.2f, blocker);
                Line(Point(markerX + 2f, 18f), Point(markerX - 2f, 22f),
                    1.2f, blocker);
            }

            Color returner = new(220, 164, 44, 255);
            foreach (int index in play.Returners)
            {
                Vector2 marker = Point(MarkerX(index), 36f);
                Raylib.DrawCircleV(marker, Math.Max(2f, 3.2f * scale), returner);
                Raylib.DrawCircleLines((int)MathF.Round(marker.X),
                    (int)MathF.Round(marker.Y), Math.Max(2f, 3.2f * scale),
                    ink);
            }
        }

        void DrawOutline(float x, float y, float width, float height, Color color)
        {
            int screenX = (int)MathF.Round(left + x * scale);
            int screenY = (int)MathF.Round(top + y * scale);
            int screenWidth = (int)MathF.Round(width * scale);
            int screenHeight = (int)MathF.Round(height * scale);
            int thickness = Math.Max(1, (int)MathF.Round(scale));
            Raylib.DrawRectangle(screenX, screenY, screenWidth, thickness, color);
            Raylib.DrawRectangle(screenX, screenY + screenHeight - thickness,
                screenWidth, thickness, color);
            Raylib.DrawRectangle(screenX, screenY, thickness, screenHeight, color);
            Raylib.DrawRectangle(screenX + screenWidth - thickness, screenY,
                thickness, screenHeight, color);
        }
    }

    public void Dispose()
    {
        if (_backdrop.Id != 0) Raylib.UnloadTexture(_backdrop);
        _backdrop = default;
    }
}
