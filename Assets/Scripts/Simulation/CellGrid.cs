using System;

namespace Simulation
{
    /// <summary>
    /// A fixed-size 2D grid of <see cref="CellState"/>, stored row-major in one flat array.
    /// Named CellGrid (not Grid) to avoid clashing with UnityEngine.Grid in files that use both.
    /// </summary>
    public sealed class CellGrid
    {
        private readonly CellState[] _cells;

        public int Width { get; }
        public int Height { get; }

        public CellGrid(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width = width;
            Height = height;
            _cells = new CellState[width * height];
        }

        public CellState this[int x, int y]
        {
            get => _cells[y * Width + x];
            set => _cells[y * Width + x] = value;
        }

        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        /// <summary>Counts the 8 surrounding cells in the given state. Out-of-bounds cells count as not matching.</summary>
        public int CountNeighbors(int x, int y, CellState state)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;

                    int nx = x + dx;
                    int ny = y + dy;
                    if (InBounds(nx, ny) && _cells[ny * Width + nx] == state) count++;
                }
            }
            return count;
        }

        public void Clear() => Array.Clear(_cells, 0, _cells.Length);

        public void CopyFrom(CellGrid other)
        {
            if (other.Width != Width || other.Height != Height)
                throw new ArgumentException("Grid dimensions must match.", nameof(other));

            Array.Copy(other._cells, _cells, _cells.Length);
        }

        /// <summary>Copies the cells out as raw bytes (row-major), e.g. for saving.</summary>
        public byte[] ToBytes()
        {
            var bytes = new byte[_cells.Length];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)_cells[i];
            return bytes;
        }

        /// <summary>Loads cells from raw bytes produced by <see cref="ToBytes"/>.</summary>
        public void LoadBytes(byte[] bytes)
        {
            if (bytes.Length != _cells.Length)
                throw new ArgumentException("Byte length must equal Width * Height.", nameof(bytes));

            for (int i = 0; i < bytes.Length; i++) _cells[i] = (CellState)bytes[i];
        }
    }
}
