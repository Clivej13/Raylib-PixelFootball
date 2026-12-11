using System.Numerics;
using Raylib_cs;
using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal sealed class ScrimmageSelectionArtwork : IDisposable
{
    private Texture2D _backdrop;

    public ScrimmageSelectionArtwork()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites",
            "UI", "football_play_select_backdrop.png");
        _backdrop = Raylib.LoadTexture(path);
        if (_backdrop.Id == 0
            || _backdrop.Width != PlaySelectionArtwork.SourceWidth
            || _backdrop.Height != PlaySelectionArtwork.SourceHeight)
        {
            Dispose();
            throw new InvalidDataException(
                $"Scrimmage selection backdrop is invalid: {path}");
        }
        Raylib.SetTextureFilter(_backdrop, TextureFilter.Point);
    }

    public void Draw(ScrimmageMatchup matchup, bool confirmed = false)
    {
        const float sourceWidth = PlaySelectionArtwork.SourceWidth;
        const float sourceHeight = PlaySelectionArtwork.SourceHeight;
        float scale = MathF.Min(Raylib.GetScreenWidth() / sourceWidth,
            Raylib.GetScreenHeight() / sourceHeight);
        float left = (Raylib.GetScreenWidth() - sourceWidth * scale) / 2f;
        float top = (Raylib.GetScreenHeight() - sourceHeight * scale) / 2f;
        Raylib.DrawTexturePro(_backdrop,
            new Rectangle(0f, 0f, sourceWidth, sourceHeight),
            new Rectangle(left, top, sourceWidth * scale, sourceHeight * scale),
            Vector2.Zero, 0f, new Color(255, 255, 255, 180));

        Color ink = new(31, 46, 66, 255);
        Color accent = new(178, 62, 50, 255);
        ScrimmageFormation formation = matchup.PlayerFormation;
        ScrimmagePlay play = matchup.PlayerPlay;
        Text(matchup.PlayerSide == FormationSide.Offense
                ? "OFFENSE  ACE 12" : "DEFENSE  4-3",
            37f, 9f, 13, ink);
        Text(confirmed ? "PLAY CALLED" : "ENTER TO CALL PLAY",
            385f, 13f, 8, accent);
        Raylib.DrawRectangleRec(
            new Rectangle(left + 39f * scale, top + 46f * scale,
                148f * scale, 69f * scale),
            new Color(196, 91, 65, 40));
        Raylib.DrawRectangleLinesEx(
            new Rectangle(left + 39f * scale, top + 46f * scale,
                148f * scale, 69f * scale),
            MathF.Max(1f, scale), accent);
        Raylib.DrawRectangleRec(
            new Rectangle(left + 47f * scale, top + 47f * scale,
                132f * scale, 45f * scale),
            new Color(231, 240, 223, 255));
        foreach (float y in new[] { 56f, 69f, 82f })
            Raylib.DrawLineEx(Point(48f, y), Point(178f, y),
                MathF.Max(1f, 0.5f * scale),
                new Color(162, 193, 157, 255));

        foreach (FormationSlot slot in formation.Slots)
        {
            float x = 113f + slot.LateralYards / 29f * 57f;
            float y = matchup.PlayerSide == FormationSide.Offense
                ? 81f + slot.DepthYards * 1.9f
                : 80f - slot.DepthYards * 1.8f;
            ScrimmageAssignment assignment = play.Assignment(slot.Id);
            if (assignment.Action == ScrimmageAction.RunGap)
                Raylib.DrawLineEx(Point(x, y - 3f),
                    Point(113f + play.RunGapLateralYards / 29f * 57f, 55f),
                    MathF.Max(1f, scale), new Color(197, 120, 35, 255));
            else if (assignment.Action == ScrimmageAction.DeepHalf)
                Raylib.DrawLineEx(Point(x, y),
                    Point(x, 50f), MathF.Max(1f, scale),
                    new Color(197, 120, 35, 255));
            Vector2 marker = Point(x, y);
            Color markerColor = assignment.Action is ScrimmageAction.RunGap
                or ScrimmageAction.DeepHalf
                ? new Color(220, 164, 44, 255)
                : new Color(39, 80, 139, 255);
            Raylib.DrawCircleV(marker, MathF.Max(2f, 2.7f * scale),
                markerColor);
            Raylib.DrawCircleLines((int)MathF.Round(marker.X),
                (int)MathF.Round(marker.Y),
                MathF.Max(2f, 2.7f * scale), ink);
        }
        int nameSize = Math.Max(10, (int)MathF.Round(10f * scale));
        Raylib.DrawText(play.Name,
            (int)MathF.Round(left + 113f * scale
                - Raylib.MeasureText(play.Name, nameSize) / 2f),
            (int)MathF.Round(top + 97f * scale), nameSize, ink);
        Text(confirmed ? "WAITING FOR THE SPOT AND FIELD CLEAR"
            : "ENTER: CALL PLAY    ESC: BACK", 40f, 272f, 8, ink);
        return;

        Vector2 Point(float x, float y) =>
            new(left + x * scale, top + y * scale);
        void Text(string value, float x, float y, int size, Color color)
        {
            int fontSize = Math.Max(10, (int)MathF.Round(size * scale));
            Raylib.DrawText(value, (int)MathF.Round(left + x * scale),
                (int)MathF.Round(top + y * scale), fontSize, color);
        }
    }

    public void Dispose()
    {
        if (_backdrop.Id != 0) Raylib.UnloadTexture(_backdrop);
        _backdrop = default;
    }
}
