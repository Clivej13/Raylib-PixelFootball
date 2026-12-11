using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RaylibPixelFootball.Game;

internal enum KickReturnAssignment { Coverage, Blocker, Returner }

internal sealed class KickReturnPlayer
{
    public int Index { get; init; }
    public KickReturnAssignment Assignment { get; init; }
    public float X { get; init; }
    public float Y { get; init; }
    public Vector2 Position => new(X, Y);
}

internal sealed class KickReturnPlay
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly KickReturnPlayer[] _players;

    private KickReturnPlay(KickReturnPlayFile file)
    {
        Id = file.Id;
        Name = file.Name;
        PrimaryReturnerIndex = file.PrimaryReturnerIndex;
        KickerIndex = file.KickerIndex;
        _players = (file.Players ?? throw new InvalidDataException("Play players are missing."))
            .OrderBy(player => player.Index).ToArray();
        Validate();
        Returners = _players.Where(player =>
            player.Assignment == KickReturnAssignment.Returner)
            .Select(player => player.Index).ToArray();
    }

    public string Id { get; }
    public string Name { get; }
    public int PrimaryReturnerIndex { get; }
    public int KickerIndex { get; }
    public IReadOnlyList<int> Returners { get; }

    public KickReturnAssignment Assignment(int index) => Player(index).Assignment;
    public Vector2 Spawn(int index) => Player(index).Position;

    public KickReturnPlay WithCoverage(KickCoveragePlay coverage)
    {
        ArgumentNullException.ThrowIfNull(coverage);
        return new KickReturnPlay(new KickReturnPlayFile
        {
            Id = $"{coverage.Id}+{Id}",
            Name = $"{coverage.Name} / {Name}",
            KickerIndex = coverage.KickerIndex,
            PrimaryReturnerIndex = PrimaryReturnerIndex,
            Players = Enumerable.Range(0, FieldPopulation.FieldCount)
                .Select(index => index < 11 ? coverage.Player(index) : Player(index))
                .ToArray()
        });
    }

    private KickReturnPlayer Player(int index)
    {
        if (index is < 0 or >= FieldPopulation.FieldCount)
            throw new ArgumentOutOfRangeException(nameof(index));
        return _players[index];
    }

    public static KickReturnPlay Load(string path)
    {
        KickReturnPlayFile file = JsonSerializer.Deserialize<KickReturnPlayFile>(
            File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"Play file is empty: {path}");
        return new KickReturnPlay(file);
    }

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Name))
            throw new InvalidDataException("Play id or name is invalid.");
        if (_players.Length != FieldPopulation.FieldCount
            || _players.Where((player, index) => player.Index != index).Any()
            || _players.Where(player => player.Assignment == KickReturnAssignment.Returner)
                .Count() is < 1 or > 11
            || PrimaryReturnerIndex is < 11 or >= FieldPopulation.FieldCount
            || KickerIndex is < 0 or >= 11
            || _players[PrimaryReturnerIndex].Assignment != KickReturnAssignment.Returner
            || _players[KickerIndex].Assignment != KickReturnAssignment.Coverage)
            throw new InvalidDataException($"Play {Id} must assign all 22 players and a primary returner.");
        foreach (KickReturnPlayer player in _players)
        {
            if (!float.IsFinite(player.X) || !float.IsFinite(player.Y)
                || !Enum.IsDefined(player.Assignment)
                || (player.Index < 11
                    ? player.Assignment != KickReturnAssignment.Coverage
                    : player.Assignment == KickReturnAssignment.Coverage))
                throw new InvalidDataException($"Play {Id} has an invalid player assignment.");
        }
    }
}

internal sealed class KickReturnPlayFile
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int PrimaryReturnerIndex { get; init; }
    public required int KickerIndex { get; init; }
    public required KickReturnPlayer[] Players { get; init; }
}
