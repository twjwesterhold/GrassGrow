using System;

namespace Simulation
{
    /// <summary>
    /// Cellular automaton for spreading grass. Plain C#: no UnityEngine dependencies,
    /// so it can be driven by any renderer (2D tilemap now, 3D later) or by tests.
    /// </summary>
    public sealed class GrassSimulation
    {
        // Double buffering: Step() reads only from _current and writes only to _next,
        // then swaps. Without this, a cell updated early in the loop would change what
        // its not-yet-updated neighbors see, making results depend on iteration order.
        private CellGrid _current;
        private CellGrid _next;

        // Terrain mask: which cells grass is allowed to occupy (e.g. dirt tiles). The grid is
        // just the island's bounding rectangle; this is what gives the island its shape.
        // It is terrain, not grass state, so it is rebuilt from the map at startup and not saved.
        private readonly bool[] _growable;

        // One 64-bit value is the whole RNG state, so it is trivial to save and restore.
        private ulong _rngState;

        public GrowthSettings Settings { get; }

        /// <summary>The grid as of the last completed step. Read-only by convention: mutate via <see cref="SetCell"/>.</summary>
        public CellGrid Grid => _current;

        public int Width => _current.Width;
        public int Height => _current.Height;
        public int StepCount { get; private set; }

        private bool _hasPrevious;

        /// <summary>True once at least one step has run since creation or the last <see cref="Restore"/>.</summary>
        public bool HasPrevious => _hasPrevious;

        /// <summary>
        /// The grid as it was before the last step. This costs nothing extra: after the buffers swap,
        /// the old "current" grid is the spare one. It is overwritten by the next Step(), so read it
        /// immediately and only when <see cref="HasPrevious"/> is true.
        /// </summary>
        public CellGrid Previous => _next;

        /// <summary>Seed the simulation was created with.</summary>
        public ulong Seed { get; }

        public GrassSimulation(int width, int height, ulong seed, GrowthSettings settings = null)
        {
            _current = new CellGrid(width, height);
            _next = new CellGrid(width, height);
            _growable = new bool[width * height];
            Settings = settings ?? new GrowthSettings();
            Seed = seed;
            _rngState = seed;
        }

        public bool IsGrowable(int x, int y) => _current.InBounds(x, y) && _growable[y * Width + x];

        public void SetGrowable(int x, int y, bool growable)
        {
            _growable[y * Width + x] = growable;
            if (!growable) _current[x, y] = CellState.Empty; // grass can't outlive its soil
        }

        /// <summary>Sets a cell's state. Ignored on non-growable cells, so grass can never be planted on water.</summary>
        public void SetCell(int x, int y, CellState state)
        {
            if (IsGrowable(x, y)) _current[x, y] = state;
        }

        public void Step()
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    _next[x, y] = NextState(x, y);
                }
            }

            (_current, _next) = (_next, _current);
            StepCount++;
            _hasPrevious = true;
        }

        private CellState NextState(int x, int y)
        {
            if (!_growable[y * Width + x]) return CellState.Empty;

            CellState state = _current[x, y];
            switch (state)
            {
                case CellState.Empty:
                {
                    int matureNeighbors = _current.CountNeighbors(x, y, CellState.Mature);
                    if (matureNeighbors == 0) return CellState.Empty; // no roll needed; keeps RNG use cheap
                    float chance = Math.Min(1f, matureNeighbors * Settings.SpreadChancePerMatureNeighbor);
                    return Roll(chance) ? CellState.Immature : CellState.Empty;
                }
                case CellState.Immature:
                    return Roll(Settings.MatureChance) ? CellState.Mature : CellState.Immature;

                case CellState.Mature:
                    return Roll(Settings.DieChance) ? CellState.Empty : CellState.Mature;

                default:
                    return state;
            }
        }

        private bool Roll(float chance)
        {
            if (chance <= 0f) return false;
            if (chance >= 1f) return true;
            return NextFloat() < chance;
        }

        // SplitMix64: tiny, fast, and good enough for gameplay randomness. We use our own
        // instead of System.Random because its output isn't guaranteed identical across
        // runtimes/versions, and its internal state can't be saved. Here the same seed
        // gives the same run everywhere, and RngState can go into a save file.
        private float NextFloat()
        {
            _rngState += 0x9E3779B97F4A7C15UL;
            ulong z = _rngState;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;

            // Top 24 bits -> float in [0, 1). 24 bits is exactly what a float mantissa can represent.
            return (z >> 40) * (1f / (1 << 24));
        }

        // --- Save/load support (the one place persistent state is exposed) ---

        /// <summary>Current RNG state; save this alongside the grid to resume a run exactly.</summary>
        public ulong RngState => _rngState;

        public void Restore(byte[] cells, ulong rngState, int stepCount)
        {
            _current.LoadBytes(cells);
            _rngState = rngState;
            StepCount = stepCount;
            _hasPrevious = false; // the saved grid has no "before"; it exists again after the next Step()
        }
    }
}
