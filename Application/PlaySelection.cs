using RaylibPixelFootball.Game;

namespace RaylibPixelFootball.Application;

internal sealed class PlaySelection
{
    public const int Columns = 3;
    public const int Rows = 3;

    public PlaySelection(PlayCatalog? catalog = null) =>
        Choices = (catalog ?? PlayCatalog.Current).Slots;

    public IReadOnlyList<PlaySlot> Choices { get; }
    public int SelectedIndex { get; private set; }
    public PlaySlot Selected => Choices[SelectedIndex];
    public bool CanStart => Selected.Available;

    public void Reset() => SelectedIndex = 0;

    public void Move(int column, int row)
    {
        if (column is < -1 or > 1 || row is < -1 or > 1)
            throw new ArgumentOutOfRangeException();
        int currentColumn = SelectedIndex % Columns;
        int currentRow = SelectedIndex / Columns;
        int nextColumn = Math.Clamp(currentColumn + column, 0, Columns - 1);
        int nextRow = Math.Clamp(currentRow + row, 0, Rows - 1);
        int nextIndex = nextRow * Columns + nextColumn;
        if (nextIndex < Choices.Count) SelectedIndex = nextIndex;
    }
}
