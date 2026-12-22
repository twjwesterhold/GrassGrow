using System.Collections.Generic;
using Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Rendering
{
    /// <summary>
    /// Bridge between the pure-C# <see cref="GrassSimulation"/> and the scene: builds the sim from
    /// the terrain tilemap, steps it via a <see cref="SimulationClock"/>, and paints the result onto
    /// the grass tilemap. All Unity-specific code lives here, so a 3D renderer could replace this file.
    /// </summary>
    public sealed class GrassRunner : MonoBehaviour
    {
        [Header("Tilemaps")]
        [SerializeField] private Tilemap _terrain;
        [Tooltip("Mature grass (and the fallback for immature if the field below is empty).")]
        [SerializeField] private Tilemap _grass;
        [Tooltip("Optional. A tilemap under the same Grid as the grass tilemap, with a LOWER sorting order, so immature grass always draws beneath mature grass.")]
        [SerializeField] private Tilemap _immatureGrass;

        [Header("Tiles")]
        [SerializeField] private TileBase _dirtTile;
        [Tooltip("Variants for immature grass. Each cell permanently uses one of these, chosen by its position.")]
        [SerializeField] private TileBase[] _immatureTiles;
        [Tooltip("Variants for mature grass. Each cell permanently uses one of these, chosen by its position.")]
        [SerializeField] private TileBase[] _matureTiles;

        [Header("Placement jitter")]
        [Tooltip("Max random offset of each tuft inside its cell, in pixels, on each axis (+/-). 0 = none.")]
        [SerializeField, Min(0)] private int _jitterPixels = 2;
        [Tooltip("How many art pixels span one grass cell (8 for 8x8 cells). Keeps offsets on the pixel grid.")]
        [SerializeField, Min(1)] private int _pixelsPerGrassCell = 8;

        [Tooltip("Mirror about half of the tufts horizontally (chosen by position, stable). Needs each sprite's pivot centered horizontally, or flipped tufts will shift sideways.")]
        [SerializeField] private bool _randomFlip = true;

        [Header("Leaning (driven by GrassBender)")]
        [Tooltip("How many art pixels the tuft's base sits BELOW the sprite's pivot (0 if the pivot is at the base). Tufts tilt around their base, so this keeps the base planted.")]
        [SerializeField, Min(0)] private int _baseBelowPivotPixels = 0;

        [Header("Simulation")]
        [SerializeField, Min(1)] private int _subdivision = 2;
        [SerializeField] private int _seed = 12345;
        [SerializeField, Min(0)] private int _startingPatches = 3;
        [Tooltip("How many grass cells to keep clear of the coastline (and of any hole in the dirt). 0 = grass may touch the edge.")]
        [SerializeField, Min(0)] private int _coastMargin = 1;

        [Header("Time controls")]
        [Tooltip("Steps per second for each speed setting. The speed action cycles through these.")]
        [SerializeField] private float[] _stepsPerSecondPresets = { 1f, 4f, 16f };
        [SerializeField, Min(0)] private int _startSpeedIndex = 1;

        [Header("Input actions (all optional)")]
        [SerializeField] private InputActionReference _togglePauseAction;
        [SerializeField] private InputActionReference _stepOnceAction;
        [SerializeField] private InputActionReference _cycleSpeedAction;
        [SerializeField] private InputActionReference _peekPreviousAction; // hold to view the previous step

        private GrassSimulation _sim;
        private SimulationClock _clock;
        private CellState[] _shown;      // what's currently painted, so we only touch tiles that changed
        private Vector3Int _grassOrigin; // grass-tilemap cell coordinate of sim cell (0, 0)
        private float _pixelWorldSize;   // world-space size of one art pixel, for pixel-snapped jitter
        private float[] _leanDegrees;    // per-cell lean angle (positive = leaning right), reapplied on every repaint
        private bool _peeking;
        private bool _needsRepaint;

        private void Awake()
        {
            if (_terrain.layoutGrid == _grass.layoutGrid)
            {
                Debug.LogError("GrassRunner: the grass tilemap must be under its own Grid (separate from the terrain's), " +
                               "because it needs a smaller cell size.", this);
                enabled = false;
                return;
            }

            if (_immatureGrass != null && _immatureGrass.layoutGrid != _grass.layoutGrid)
            {
                Debug.LogError("GrassRunner: the immature grass tilemap must be a child of the same Grid as the grass tilemap.", this);
                enabled = false;
                return;
            }

            // Make the grass grid match the terrain automatically: same origin, cell size / subdivision.
            _grass.layoutGrid.cellSize = _terrain.layoutGrid.cellSize / _subdivision;
            _pixelWorldSize = _grass.layoutGrid.cellSize.x / _pixelsPerGrassCell;

            _terrain.CompressBounds();
            BoundsInt bounds = _terrain.cellBounds;

            int width = bounds.size.x * _subdivision;
            int height = bounds.size.y * _subdivision;
            _sim = new GrassSimulation(width, height, (ulong)_seed);
            _clock = new SimulationClock(_stepsPerSecondPresets, _startSpeedIndex);
            _shown = new CellState[width * height];
            _leanDegrees = new float[width * height];
            _grassOrigin = new Vector3Int(bounds.xMin * _subdivision, bounds.yMin * _subdivision, 0);

            // Which grass cells sit on dirt? Each grass cell lies inside exactly one terrain cell.
            var onDirt = new bool[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    var groundCell = new Vector3Int(bounds.xMin + x / _subdivision, bounds.yMin + y / _subdivision, 0);
                    onDirt[y * width + x] = _terrain.GetTile(groundCell) == _dirtTile;
                }
            }

            // Keep grass off the coastline: shrink the dirt mask by _coastMargin grass cells.
            // This is independent of the tile art, so it works however the rule tile's edges look.
            bool[] allowed = Erode(onDirt, width, height, _coastMargin);

            var growable = new List<Vector2Int>();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool ok = allowed[y * width + x];
                    _sim.SetGrowable(x, y, ok);
                    if (ok) growable.Add(new Vector2Int(x, y));
                }
            }

            if (growable.Count == 0)
            {
                Debug.LogWarning("GrassRunner: no growable cells. The terrain tilemap has no tiles matching the " +
                                 "Dirt Tile slot (is it the same asset you painted with, and is the terrain slot " +
                                 "the tilemap you painted on?).", this);
            }

            // Temporary seeding (replace with click-to-plant via Input System later).
            // The runner's own System.Random is fine here: it only picks start positions.
            var rng = new System.Random(_seed);
            for (int i = 0; i < _startingPatches && growable.Count > 0; i++)
            {
                Vector2Int p = growable[rng.Next(growable.Count)];
                _sim.SetCell(p.x, p.y, CellState.Mature);
            }

            Repaint(_sim.Grid);
        }

        // Actions from an asset start disabled; enable/disable them with this component.
        private void OnEnable() => SetActionsEnabled(true);
        private void OnDisable() => SetActionsEnabled(false);

        private void SetActionsEnabled(bool on)
        {
            foreach (InputActionReference reference in new[] { _togglePauseAction, _stepOnceAction, _cycleSpeedAction, _peekPreviousAction })
            {
                if (reference == null) continue;
                if (on) reference.action.Enable();
                else reference.action.Disable();
            }
        }

        // --- Public API: input actions and UI buttons both go through these ---

        public bool Paused => _clock != null && _clock.Paused;
        public float StepsPerSecond => _clock?.StepsPerSecond ?? 0f;
        public int SpeedIndex => _clock?.SpeedIndex ?? 0;
        public int StepCount => _sim?.StepCount ?? 0;

        public void TogglePause() => _clock?.TogglePause();
        public void StepOnce() => _clock?.RequestStep();
        public void CycleSpeed() => _clock?.CycleSpeed();

        // --- Hooks for GrassBender (purely cosmetic leaning of tufts; the sim never sees this) ---

        public bool IsReady => _sim != null;
        public int GrassWidth => _sim?.Width ?? 0;
        public int GrassHeight => _sim?.Height ?? 0;
        public float GrassCellSize => _grass.layoutGrid.cellSize.x;

        /// <summary>What is currently drawn at a grass cell (may be the previous step while peeking).</summary>
        public CellState ShownStateAt(int x, int y) => _shown[y * GrassWidth + x];

        public bool TryGetCell(Vector3 world, out int x, out int y)
        {
            Vector3Int c = _grass.WorldToCell(world);
            x = c.x - _grassOrigin.x;
            y = c.y - _grassOrigin.y;
            return _sim != null && x >= 0 && x < _sim.Width && y >= 0 && y < _sim.Height;
        }

        public Vector3 CellCenterWorld(int x, int y) =>
            _grass.GetCellCenterWorld(_grassOrigin + new Vector3Int(x, y, 0));

        /// <summary>Tilts the tuft at a cell sideways by this many degrees (positive = leaning right, 0 = upright), pivoting at its base.</summary>
        public void SetLean(int x, int y, float degrees)
        {
            int i = y * GrassWidth + x;
            _leanDegrees[i] = degrees;

            CellState state = _shown[i];
            if (state == CellState.Empty) return;

            Tilemap map = state == CellState.Immature && _immatureGrass != null ? _immatureGrass : _grass;
            map.SetTransformMatrix(_grassOrigin + new Vector3Int(x, y, 0), TransformFor(x, y, degrees));
        }

        private void Update()
        {
            if (_togglePauseAction != null && _togglePauseAction.action.WasPressedThisFrame()) TogglePause();
            if (_stepOnceAction != null && _stepOnceAction.action.WasPressedThisFrame()) StepOnce();
            if (_cycleSpeedAction != null && _cycleSpeedAction.action.WasPressedThisFrame()) CycleSpeed();

            int steps = _clock.Tick(Time.deltaTime);
            for (int i = 0; i < steps; i++) _sim.Step();
            if (steps > 0) _needsRepaint = true;

            bool wantPeek = _peekPreviousAction != null && _peekPreviousAction.action.IsPressed() && _sim.HasPrevious;
            if (wantPeek != _peeking)
            {
                _peeking = wantPeek;
                _needsRepaint = true;
            }

            if (_needsRepaint)
            {
                _needsRepaint = false;
                Repaint(_peeking ? _sim.Previous : _sim.Grid);
            }
        }

        private void Repaint(CellGrid grid)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    CellState state = grid[x, y];
                    int i = y * grid.Width + x;
                    if (_shown[i] == state) continue;

                    _shown[i] = state;
                    var cell = _grassOrigin + new Vector3Int(x, y, 0);

                    // A cell lives on exactly one layer: immature on the lower tilemap (if there is one),
                    // everything else on the main one. Clear the layer it's leaving, then place it.
                    Tilemap immatureMap = _immatureGrass != null ? _immatureGrass : _grass;
                    Tilemap target = state == CellState.Immature ? immatureMap : _grass;
                    Tilemap other = state == CellState.Immature ? _grass : immatureMap;
                    if (other != target) other.SetTile(cell, null);

                    target.SetTile(cell, TileFor(state, x, y));

                    // SetTile resets the cell's transform, so the offset is applied after every placement.
                    if (state != CellState.Empty)
                    {
                        target.SetTransformMatrix(cell, TransformFor(x, y, _leanDegrees[i]));
                    }
                }
            }
        }

        /// <summary>
        /// Shrinks the true region of a mask: each pass keeps a cell only if it and all 8 neighbors are
        /// true. Cells outside the grid count as false, so the grid border erodes too.
        /// </summary>
        private static bool[] Erode(bool[] mask, int width, int height, int passes)
        {
            bool[] current = mask;
            for (int pass = 0; pass < passes; pass++)
            {
                var next = new bool[current.Length];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        bool keep = true;
                        for (int dy = -1; dy <= 1 && keep; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx;
                                int ny = y + dy;
                                if (nx < 0 || nx >= width || ny < 0 || ny >= height || !current[ny * width + nx])
                                {
                                    keep = false;
                                    break;
                                }
                            }
                        }
                        next[y * width + x] = keep;
                    }
                }
                current = next;
            }
            return current;
        }

        private TileBase TileFor(CellState state, int x, int y) => state switch
        {
            CellState.Immature => Pick(_immatureTiles, x, y),
            CellState.Mature => Pick(_matureTiles, x, y),
            _ => null, // null clears the tile
        };

        /// <summary>
        /// The full per-tuft transform: its jitter offset plus a rigid tilt about the tuft's base.
        /// Tile transforms rotate around the sprite's pivot, so when the base sits below the pivot
        /// we add a translation that puts the base back where it was.
        /// </summary>
        private Matrix4x4 TransformFor(int x, int y, float leanDegrees)
        {
            Vector3 jitter = JitterFor(x, y);

            // TRS applies scale first, then rotation, so a mirrored tuft still tilts about its base
            // in the same direction. The mirror is about the sprite's pivot.
            Vector3 scale = IsFlipped(x, y) ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            if (leanDegrees == 0f) return Matrix4x4.TRS(jitter, Quaternion.identity, scale);

            // Unity's +Z rotation is counter-clockwise, so leaning right is a negative angle.
            float theta = -leanDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(theta);
            float cos = Mathf.Cos(theta);

            // Rotate about the base point B = (0, -b) relative to the pivot: translation = B - R*B.
            float b = _baseBelowPivotPixels * _pixelWorldSize;
            var baseFix = new Vector3(-b * sin, b * (cos - 1f), 0f);

            return Matrix4x4.TRS(jitter + baseFix, Quaternion.Euler(0f, 0f, -leanDegrees), scale);
        }

        /// <summary>
        /// Stable per-cell coin flip for mirroring. Uses a different hash input than the variant pick
        /// and jitter so the three choices don't correlate. Cosmetic only; never the sim's RNG.
        /// </summary>
        private bool IsFlipped(int x, int y) => _randomFlip && (Hash(x - 5081, y + 2749) & 1u) == 1u;

        /// <summary>
        /// A stable per-cell offset in whole art pixels (so tufts stay on the pixel grid), derived from
        /// the cell position. Like the variant pick, this is cosmetic and never touches the sim's RNG.
        /// </summary>
        private Vector3 JitterFor(int x, int y)
        {
            if (_jitterPixels == 0) return Vector3.zero;

            int range = _jitterPixels * 2 + 1;
            int dx = (int)(Hash(x + 9173, y - 4421) % (uint)range) - _jitterPixels;
            int dy = (int)(Hash(y + 31337, x - 7919) % (uint)range) - _jitterPixels;
            return new Vector3(dx * _pixelWorldSize, dy * _pixelWorldSize, 0f);
        }

        /// <summary>
        /// Chooses a variant by hashing the cell position, so a given cell always looks the same
        /// (no flicker on repaint) and neighboring cells vary. Deliberately not the sim's RNG:
        /// how things look must never consume or alter the simulation's random stream.
        /// </summary>
        private static TileBase Pick(TileBase[] variants, int x, int y)
        {
            if (variants == null || variants.Length == 0) return null;
            if (variants.Length == 1) return variants[0];
            return variants[(int)(Hash(x, y) % (uint)variants.Length)];
        }

        private static uint Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x * 73856093u ^ (uint)y * 19349663u;
                h ^= h >> 13;
                h *= 0x85EBCA6Bu;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
