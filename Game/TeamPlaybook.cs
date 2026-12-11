using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaylibPixelFootball.Game;

internal enum FormationSide { Offense, Defense }
internal enum ScrimmagePlayKind { Run, Coverage }
internal enum ScrimmageAction { Block, Stalk, Handoff, RunGap, Rush, Man, DeepHalf }

internal sealed class FormationSlot
{
    public required string Id { get; init; }
    public required RosterPosition Position { get; init; }
    public required int Depth { get; init; }
    public required float LateralYards { get; init; }
    public required float DepthYards { get; init; }

    public Vector2 WorldPosition(Vector2 spot, int offenseDirection) =>
        new(spot.X + LateralYards * PlayerEntity.WorldUnitsPerYard,
            spot.Y + offenseDirection * DepthYards * PlayerEntity.WorldUnitsPerYard);
}

internal sealed class ScrimmageAssignment
{
    public required string Slot { get; init; }
    public required ScrimmageAction Action { get; init; }
    public string? TargetSlot { get; init; }
}

internal sealed class ScrimmagePlay
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required ScrimmagePlayKind Kind { get; init; }
    public string? BallCarrierSlot { get; init; }
    public float RunGapLateralYards { get; init; }
    public required ScrimmageAssignment[] Assignments { get; init; }

    public ScrimmageAssignment Assignment(string slot) =>
        Assignments.Single(assignment => assignment.Slot == slot);
}

internal sealed class ScrimmageFormation
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required FormationSide Side { get; init; }
    public required string Personnel { get; init; }
    public required FormationSlot[] Slots { get; init; }
    public required ScrimmagePlay[] Plays { get; init; }
    public FormationSlot Slot(string id) => Slots.Single(slot => slot.Id == id);
    public ScrimmagePlay Play(string id) => Plays.Single(play => play.Id == id);
}

internal sealed class TeamPlaybook
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private static readonly Lazy<TeamPlaybook> Home = new(() => Load(TeamId.Home));
    private static readonly Lazy<TeamPlaybook> Away = new(() => Load(TeamId.Away));
    private readonly ScrimmageFormation[] _formations;

    private TeamPlaybook(TeamId team, PlaybookFile file)
    {
        Team = team;
        Id = file.Id;
        _formations = file.Formations
            ?? throw new InvalidDataException("Playbook formations are missing.");
        Validate();
        TeamRoster roster = TeamRoster.Load(team);
        foreach (ScrimmageFormation formation in _formations)
            foreach (FormationSlot slot in formation.Slots)
                if (!roster.Players.Any(member => member.GameDayActive
                    && member.Position == slot.Position
                    && member.Depth == slot.Depth))
                    throw new InvalidDataException(
                        $"{team} lacks {slot.Position} depth {slot.Depth} for {formation.Id}.");
    }

    public TeamId Team { get; }
    public string Id { get; }
    public IReadOnlyList<ScrimmageFormation> Formations => _formations;
    public ScrimmageFormation Formation(string id) =>
        _formations.Single(formation => formation.Id == id);
    public ScrimmageFormation First(FormationSide side) =>
        _formations.First(formation => formation.Side == side);

    public static TeamPlaybook ForTeam(TeamId team) => team switch
    {
        TeamId.Home => Home.Value,
        TeamId.Away => Away.Value,
        _ => throw new ArgumentOutOfRangeException(nameof(team))
    };

    public static TeamPlaybook Load(TeamId team, string? path = null)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "Assets", "Playbooks",
            "shared.json");
        PlaybookFile file = JsonSerializer.Deserialize<PlaybookFile>(
            File.ReadAllText(path), Options)
            ?? throw new InvalidDataException($"Playbook is empty: {path}");
        return new TeamPlaybook(team, file);
    }

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || _formations.Length == 0
            || _formations.Select(formation => formation.Id)
                .Distinct(StringComparer.Ordinal).Count() != _formations.Length
            || !_formations.Any(formation => formation.Side == FormationSide.Offense)
            || !_formations.Any(formation => formation.Side == FormationSide.Defense))
            throw new InvalidDataException("Playbook needs unique offensive and defensive formations.");

        foreach (ScrimmageFormation formation in _formations)
        {
            if (string.IsNullOrWhiteSpace(formation.Id)
                || string.IsNullOrWhiteSpace(formation.Name)
                || string.IsNullOrWhiteSpace(formation.Personnel)
                || !Enum.IsDefined(formation.Side)
                || formation.Slots is null || formation.Slots.Length != 11
                || formation.Plays is null || formation.Plays.Length == 0
                || formation.Slots.Select(slot => slot.Id)
                    .Distinct(StringComparer.Ordinal).Count() != 11
                || formation.Slots.Any(slot => string.IsNullOrWhiteSpace(slot.Id)
                    || !Enum.IsDefined(slot.Position) || slot.Depth < 1
                    || !float.IsFinite(slot.LateralYards)
                    || !float.IsFinite(slot.DepthYards)
                    || MathF.Abs(slot.LateralYards) > 29f
                    || MathF.Abs(slot.DepthYards) > 20f)
                || formation.Slots.GroupBy(slot => slot.Position)
                    .Any(group => group.Select(slot => slot.Depth).Distinct().Count()
                        != group.Count())
                || formation.Plays.Select(play => play.Id)
                    .Distinct(StringComparer.Ordinal).Count() != formation.Plays.Length)
                throw new InvalidDataException($"Invalid formation: {formation.Id}");

            foreach (ScrimmagePlay play in formation.Plays)
            {
                if (string.IsNullOrWhiteSpace(play.Id)
                    || string.IsNullOrWhiteSpace(play.Name)
                    || !Enum.IsDefined(play.Kind)
                    || play.Assignments is null || play.Assignments.Length != 11
                    || play.Assignments.Select(assignment => assignment.Slot)
                        .Distinct(StringComparer.Ordinal).Count() != 11
                    || play.Assignments.Any(assignment =>
                        !formation.Slots.Any(slot => slot.Id == assignment.Slot)
                        || !Enum.IsDefined(assignment.Action))
                    || formation.Side == FormationSide.Offense
                        && (play.Kind != ScrimmagePlayKind.Run
                            || !float.IsFinite(play.RunGapLateralYards)
                            || MathF.Abs(play.RunGapLateralYards) > 20f
                            || !formation.Slots.Any(slot => slot.Id == play.BallCarrierSlot)
                            || play.Assignment(play.BallCarrierSlot!).Action
                                != ScrimmageAction.RunGap)
                    || formation.Side == FormationSide.Defense
                        && (play.Kind != ScrimmagePlayKind.Coverage
                            || play.Assignments.Any(assignment =>
                                assignment.Action == ScrimmageAction.Man
                                && (string.IsNullOrWhiteSpace(assignment.TargetSlot)
                                    || !_formations.Any(other =>
                                        other.Side == FormationSide.Offense
                                        && other.Slots.Any(slot =>
                                            slot.Id == assignment.TargetSlot)))))
                    || play.Assignments.Any(assignment =>
                        formation.Side == FormationSide.Offense
                            ? assignment.Action is not (ScrimmageAction.Block
                                or ScrimmageAction.Stalk or ScrimmageAction.Handoff
                                or ScrimmageAction.RunGap)
                            : assignment.Action is not (ScrimmageAction.Rush
                                or ScrimmageAction.Man or ScrimmageAction.DeepHalf)))
                    throw new InvalidDataException(
                        $"Invalid play {play.Id} in formation {formation.Id}.");
            }
        }
    }
}

internal sealed class PlaybookFile
{
    public required string Id { get; init; }
    public required ScrimmageFormation[] Formations { get; init; }
}
