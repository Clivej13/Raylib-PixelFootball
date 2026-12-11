using System.Text.Json;

namespace RaylibPixelFootball.Game;

internal readonly record struct PlaySlot(string Name, KickReturnPlay? Play)
{
    public bool Available => Play is not null;
}

internal sealed class PlayCatalog
{
    private static readonly Lazy<PlayCatalog> Loaded = new(() =>
        Load(Path.Combine(AppContext.BaseDirectory, "Assets", "Plays", "catalog.json")));
    private readonly PlaySlot[] _slots;

    private PlayCatalog(PlaySlot[] slots) => _slots = slots;

    public static PlayCatalog Current => Loaded.Value;
    public IReadOnlyList<PlaySlot> Slots => _slots;
    public KickReturnPlay DefaultPlay => _slots[0].Play!;

    public KickReturnPlay PickCpuReturn(Random? random = null)
    {
        KickReturnPlay[] plays = _slots
            .Where(slot => slot.Available)
            .Select(slot => slot.Play!)
            .ToArray();
        if (plays.Length == 0)
            throw new InvalidOperationException("No return plays are available.");
        return plays[(random ?? Random.Shared).Next(plays.Length)];
    }

    public static PlayCatalog Load(string path)
    {
        PlayCatalogFile file = JsonSerializer.Deserialize<PlayCatalogFile>(
            File.ReadAllText(path))
            ?? throw new InvalidDataException($"Play catalog is empty: {path}");
        if (file.GridColumns != 3 || file.GridRows != 3
            || file.Slots is null || file.Slots.Length is < 1 or > 9)
            throw new InvalidDataException("The play catalog needs one to nine plays.");

        string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var slots = new PlaySlot[file.Slots.Length];
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < file.Slots.Length; index++)
        {
            string? playFile = file.Slots[index].PlayFile;
            if (string.IsNullOrWhiteSpace(playFile)
                || playFile != Path.GetFileName(playFile)
                || !playFile.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Play catalog contains an invalid filename.");
            KickReturnPlay play = KickReturnPlay.Load(Path.Combine(directory, playFile));
            if (!ids.Add(play.Id))
                throw new InvalidDataException($"Duplicate play id: {play.Id}");
            slots[index] = new PlaySlot(play.Name, play);
        }
        return new PlayCatalog(slots);
    }
}

internal sealed class PlayCatalogFile
{
    public required int GridColumns { get; init; }
    public required int GridRows { get; init; }
    public required PlayCatalogSlot[] Slots { get; init; }
}

internal sealed class PlayCatalogSlot
{
    public required string PlayFile { get; init; }
}
