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
        [SerializeField] private Tilemap _grass;

        [Header("Tiles")]
        [SerializeField] private TileBase _dirtTile;
        [SerializeField] private TileBase _immatureTile;
        [SerializeField] private TileBase _matureTile;

        [Header("Simulation")]
        [SerializeField, Min(1)] private int _subdivision = 2;
        [SerializeField] private int _seed = 12345;
        [SerializeField, Min(0)] private int _startingPatches = 3;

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

            // Make the grass grid match the terrain automatically: same origin, cell size / subdivision.
            _grass.layoutGrid.cellSize = _terrain.layoutGrid.cellSize / _subdivision;

            _terrain.CompressBounds();
            BoundsInt bounds = _terrain.cellBounds;

            int width = bounds.size.x * _subdivision;
            int height = bounds.size.y * _subdivision;
            _sim = new GrassSimulation(width, height, (ulong)_seed);
            _clock = new SimulationClock(_stepsPerSecondPresets, _startSpeedIndex);
            _shown = new CellState[width * height];
            _grassOrigin = new Vector3Int(bounds.xMin * _subdivision, bounds.yMin * _subdivision, 0);

            var growable = new List<Vector2Int>();
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Each grass cell sits inside exactly one terrain cell; ask that tile if it's dirt.
                    var groundCell = new Vector3Int(bounds.xMin + x / _subdivision, bounds.yMin + y / _subdivision, 0);
                    bool isDirt = _terrain.GetTile(groundCell) == _dirtTile;
                    _sim.SetGrowable(x, y, isDirt);
                    if (isDirt) growable.Add(new Vector2Int(x, y));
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

        private void Update()
        {
            if (_togglePauseAction != null && _togglePauseAction.action.WasPressedThisFrame())
            {
                _clock.TogglePause();
                Debug.Log(_clock.Paused ? "Paused" : "Resumed", this);
            }
            if (_stepOnceAction != null && _stepOnceAction.action.WasPressedThisFrame()) _clock.RequestStep();
            if (_cycleSpeedAction != null && _cycleSpeedAction.action.WasPressedThisFrame())
            {
                _clock.CycleSpeed();
                Debug.Log($"Speed: {_clock.StepsPerSecond} steps/sec", this);
            }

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
                    _grass.SetTile(_grassOrigin + new Vector3Int(x, y, 0), TileFor(state));
                }
            }
        }

        private TileBase TileFor(CellState state) => state switch
        {
            CellState.Immature => _immatureTile,
            CellState.Mature => _matureTile,
            _ => null, // null clears the tile
        };
    }
}
