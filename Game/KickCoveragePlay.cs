using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaylibPixelFootball.Game;

internal sealed class KickCoveragePlay
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private static readonly Lazy<KickCoveragePlay> Loaded = new(() =>
        Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Plays",
            "kick_coverage_standard.json")));
    private readonly KickReturnPlayer[] _players;

    private KickCoveragePlay(KickCoveragePlayFile file)
    {
        Id = file.Id;
        Name = file.Name;
        KickerIndex = file.KickerIndex;
        _players = (file.Players
            ?? throw new InvalidDataException("Coverage players are missing."))
            .OrderBy(player => player.Index).ToArray();
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name)
            || KickerIndex is < 0 or >= 11
            || _players.Length != 11
            || _players.Where((player, index) => player.Index != index).Any()
            || _players.Any(player => player.Assignment != KickReturnAssignment.Coverage
                || !float.IsFinite(player.X) || !float.IsFinite(player.Y)))
            throw new InvalidDataException($"Invalid kicking play: {Id}");
    }

    public static KickCoveragePlay Current => Loaded.Value;
    public string Id { get; }
    public string Name { get; }
    public int KickerIndex { get; }
    public Vector2 Spawn(int index) => Player(index).Position;
    public KickReturnPlayer Player(int index)
    {
        if (index is < 0 or >= 11)
            throw new ArgumentOutOfRangeException(nameof(index));
        return _players[index];
    }

    public static KickCoveragePlay Load(string path)
    {
        KickCoveragePlayFile file = JsonSerializer.Deserialize<KickCoveragePlayFile>(
            File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Kicking play is empty: {path}");
        return new KickCoveragePlay(file);
    }
}

internal sealed class KickCoveragePlayFile
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int KickerIndex { get; init; }
    public required KickReturnPlayer[] Players { get; init; }
}
