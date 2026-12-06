namespace Simulation
{
    /// <summary>
    /// Per-cell state. Stored as a byte so a grid is one compact array and
    /// serializes trivially. The numeric values are part of the save format: don't reorder.
    /// </summary>
    public enum CellState : byte
    {
        Empty = 0,
        Immature = 1,
        Mature = 2,
    }
}
