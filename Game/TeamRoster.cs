using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaylibPixelFootball.Game;

internal enum RosterPosition { QB, RB, WR, TE, OL, DL, LB, CB, S, K, P, LS }

internal sealed class RosterMember
{
    public required string Id { get; init; }
    public required RosterPosition Position { get; init; }
    public required int Depth { get; init; }
    public required bool Starter { get; init; }
    public bool Captain { get; init; }
    public required bool GameDayActive { get; init; }
    public required int KickoffSlot { get; init; }
    public int GroupIndex => RosterLayout.GroupIndex(Position);
}

internal sealed class TeamRoster
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public required TeamId Team { get; init; }
    public required RosterMember[] Players { get; init; }
    public IReadOnlyList<RosterMember> KickoffLineup =>
        Players.Where(player => player.KickoffSlot >= 0)
            .OrderBy(player => player.KickoffSlot).ToArray();
    public IReadOnlyList<RosterMember> Sideline =>
        Players.Where(player => player.KickoffSlot < 0).ToArray();
    public IReadOnlyList<RosterMember> Captains =>
        Players.Where(player => player.Captain).ToArray();
    public int ActiveCount => Players.Count(player => player.GameDayActive);

    public static TeamRoster Load(TeamId team)
    {
        string file = team == TeamId.Home ? "home_roster.json" : "away_roster.json";
        return Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Teams", file), team);
    }

    public static TeamRoster Load(string path, TeamId expectedTeam)
    {
        TeamRoster roster = JsonSerializer.Deserialize<TeamRoster>(File.ReadAllText(path), Options)
            ?? throw new InvalidDataException($"Roster is empty: {path}");
        roster.Validate(expectedTeam);
        return roster;
    }

    private void Validate(TeamId expectedTeam)
    {
        if (Team != expectedTeam || Players is null || Players.Length != 53
            || ActiveCount != 48
            || Players.Select(player => player.Id).Distinct(StringComparer.Ordinal).Count() != 53
            || Captains.Count != 5
            || Players.Any(player => string.IsNullOrWhiteSpace(player.Id)
                || !Enum.IsDefined(player.Position)
                || player.Depth < 1
                || player.Starter && !player.GameDayActive
                || player.Captain && (!player.Starter || !player.GameDayActive)
                || player.KickoffSlot is < -1 or > 10
                || player.KickoffSlot >= 0 && !player.GameDayActive)
            || Players.GroupBy(player => player.Position)
                .Any(group => group.Select(player => player.Depth).Distinct().Count() != group.Count())
            || KickoffLineup.Count != 11
            || KickoffLineup.Select(player => player.KickoffSlot).Distinct().Count() != 11
            || Players.Count(player => player.Position == RosterPosition.OL
                && player.GameDayActive) < 8)
            throw new InvalidDataException($"Invalid 53-player, 48-active roster: {expectedTeam}");
    }
}
