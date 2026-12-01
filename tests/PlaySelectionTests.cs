using System.Buffers.Binary;
using RaylibPixelFootball.Application;
using RaylibPixelFootball.Game;
using Xunit;

namespace RaylibPixelFootball.Tests;

public sealed class PlaySelectionTests
{
    [Fact]
    public void GridNavigationAndAvailabilityMatchThePlaybook()
    {
        var selection = new PlaySelection();
        Assert.Equal(2, selection.Choices.Count);
        Assert.Equal("ONE RETURNER", selection.Selected.Name);
        Assert.Equal("kick-return-single", selection.Selected.Play!.Id);
        Assert.True(selection.CanStart);

        selection.Move(1, 0);
        Assert.Equal(1, selection.SelectedIndex);
        Assert.True(selection.CanStart);
        Assert.Equal("kick-return-double", selection.Selected.Play!.Id);
        Assert.Equal("TWO RETURNERS", selection.Selected.Name);
        selection.Move(0, 1);
        Assert.Equal(1, selection.SelectedIndex);
        selection.Move(1, 0);
        Assert.Equal(1, selection.SelectedIndex);
        selection.Move(-1, 0);
        Assert.Equal(0, selection.SelectedIndex);
        selection.Reset();
        Assert.Equal(0, selection.SelectedIndex);
        Assert.True(selection.CanStart);
    }

    [Fact]
    public void CatalogReferencesIndependentPlayFiles()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "Assets", "Plays");
        using var document = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText(Path.Combine(directory, "catalog.json")));
        string[] files = document.RootElement.GetProperty("Slots")
            .EnumerateArray()
            .Where(slot => slot.TryGetProperty("PlayFile", out _))
            .Select(slot => slot.GetProperty("PlayFile").GetString()!)
            .ToArray();
        Assert.Equal(2, files.Length);
        Assert.Equal(2, files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (string file in files)
            Assert.True(File.Exists(Path.Combine(directory, file)));
    }

    [Fact]
    public void BackdropIsPackagedAtItsExpectedSize()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "Sprites", "UI",
            "football_play_select_backdrop.png");
        Assert.True(File.Exists(path));
        using var stream = File.OpenRead(path);
        byte[] header = new byte[24];
        stream.ReadExactly(header);
        Assert.Equal(PlaySelectionArtwork.SourceWidth,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(PlaySelectionArtwork.SourceHeight,
            BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }
}
