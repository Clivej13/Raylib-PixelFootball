using System.Numerics;

namespace RaylibPixelFootball.Game;

internal readonly record struct PlayerSpawn(
    Vector2 Position, int DirectionIndex, float AnimationPhase, TeamId Team);

internal static class FieldPopulation
{
    public const int FieldCount = 22;
    public const int SidelineCount = 84;

    public static PlayerSpawn[] CreateField()
    {
        var spawns = new PlayerSpawn[FieldCount];
        for (int i = 0; i < FieldCount; i++)
        {
            int column = i % 11;
            bool home = i < 11;
            spawns[i] = new PlayerSpawn(
                new Vector2(65 + column * 19, home ? 105 : 75),
                home ? 0 : 4,
                (i % 8) * 0.1f,
                home ? TeamId.Home : TeamId.Away);
        }
        return spawns;
    }

    public static PlayerSpawn[] CreateSidelines(TeamRoster home, TeamRoster away,
        float fieldTop = -170f)
    {
        PlayerSpawn[] spawns = [.. new[] { home, away }
            .SelectMany(roster => roster.Sideline.Select((member, index) =>
                new PlayerSpawn(RosterLayout.SidelinePosition(roster, member, fieldTop),
                    roster.Team == TeamId.Home ? 2 : 6,
                    index % 8 * 0.1f, roster.Team)))];
        if (spawns.Length != SidelineCount)
            throw new InvalidDataException("Sideline roster needs 42 players per team.");
        return spawns;
    }
}
