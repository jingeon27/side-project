namespace EarthB.Desktop;

// Picking and drawing share the same wrapped 32×32 coordinates, even at the four corners.
internal readonly struct MapCamera(int focus, bool follow)
{
    public int Span => follow ? 16 : 32;
    public int Scale => 32 / Span;
    private int Left => follow ? focus % 32 - Span / 2 : 0;
    private int Top => follow ? focus / 32 - Span / 2 : 0;

    public (int X, int Y) Position(int cell) =>
        ((cell % 32 - Left + 32) % 32, (cell / 32 - Top + 32) % 32);

    public int Cell(int x, int y) => (y + Top + 32) % 32 * 32 + (x + Left + 32) % 32;
}
