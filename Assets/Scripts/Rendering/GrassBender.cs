using System.Collections.Generic;
using Simulation;
using UnityEngine;

namespace Rendering
{
    /// <summary>
    /// Tilts grass away from things walking through it. A tuft eases toward its target tilt and holds
    /// it for as long as the mover stays close, then eases back upright once the mover leaves.
    /// Purely visual: it only asks <see cref="GrassRunner"/> to tilt tufts and never touches the sim.
    /// Only disturbed tufts are tracked, so the cost scales with how much grass is near a mover.
    /// </summary>
    public sealed class GrassBender : MonoBehaviour
    {
        [SerializeField] private GrassRunner _runner;
        [Tooltip("Anything that should push grass aside (the player, animals, ...).")]
        [SerializeField] private Transform[] _movers;

        [Header("Feel")]
        [Tooltip("World-space distance within which a mover disturbs grass.")]
        [SerializeField, Min(0.1f)] private float _radius = 0.6f;
        [Tooltip("Tilt of the closest tufts at full push, in degrees.")]
        [SerializeField, Min(0f)] private float _maxLeanDegrees = 20f;
        [Tooltip("How quickly a tuft tilts over when pushed (per second). Higher = snappier.")]
        [SerializeField, Min(0.1f)] private float _leanSpeed = 14f;
        [Tooltip("How quickly a tuft returns upright after the mover leaves (per second). Lower = lingers longer.")]
        [SerializeField, Min(0.1f)] private float _recoverSpeed = 5f;
        [Tooltip("Tilt snaps to multiples of this angle, which keeps rotated pixel art from shimmering. 0 = no snapping.")]
        [SerializeField, Min(0f)] private float _angleStepDegrees = 5f;

        private struct Lean
        {
            public float Degrees;  // current tilt
            public int Applied;    // last snapped tilt sent to the runner, in steps (to avoid redundant tile writes)
        }

        private readonly Dictionary<int, Lean> _leans = new Dictionary<int, Lean>();
        private readonly Dictionary<int, float> _targets = new Dictionary<int, float>();
        private readonly List<int> _keys = new List<int>(); // scratch list so we can edit _leans while looping

        private void Update()
        {
            if (!_runner.IsReady) return;

            float dt = Time.deltaTime;
            int width = _runner.GrassWidth;
            float step = _angleStepDegrees > 0f ? _angleStepDegrees : 1f;

            GatherTargets(width);

            foreach (KeyValuePair<int, float> pair in _targets)
            {
                if (!_leans.ContainsKey(pair.Key)) _leans[pair.Key] = default;
            }

            _keys.Clear();
            _keys.AddRange(_leans.Keys);
            foreach (int key in _keys)
            {
                Lean lean = _leans[key];
                float target = _targets.TryGetValue(key, out float t) ? t : 0f;

                // Ease toward the target with no overshoot: tilting further uses the lean speed,
                // relaxing toward upright uses the (slower) recover speed. A constant target means
                // a constant tilt, so a tuft stays put for as long as it's being pressed.
                float rate = Mathf.Abs(target) >= Mathf.Abs(lean.Degrees) ? _leanSpeed : _recoverSpeed;
                lean.Degrees = Mathf.Lerp(lean.Degrees, target, 1f - Mathf.Exp(-rate * dt));

                bool settled = target == 0f && Mathf.Abs(lean.Degrees) < step * 0.5f;
                int steps = settled ? 0 : Mathf.RoundToInt(lean.Degrees / step);

                if (steps != lean.Applied)
                {
                    _runner.SetLean(key % width, key / width, steps * step);
                    lean.Applied = steps;
                }

                if (settled) _leans.Remove(key);
                else _leans[key] = lean;
            }
        }

        /// <summary>Works out which grass cells are being pushed this frame, and how far.</summary>
        private void GatherTargets(int width)
        {
            _targets.Clear();

            float cellSize = _runner.GrassCellSize;
            int height = _runner.GrassHeight;
            int reach = Mathf.CeilToInt(_radius / cellSize);

            foreach (Transform mover in _movers)
            {
                if (mover == null) continue;

                Vector3 p = mover.position;
                if (!_runner.TryGetCell(p, out int cx, out int cy)) continue;

                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int x = cx + dx;
                        int y = cy + dy;
                        if (x < 0 || x >= width || y < 0 || y >= height) continue;
                        if (_runner.ShownStateAt(x, y) == CellState.Empty) continue;

                        Vector3 center = _runner.CellCenterWorld(x, y);
                        float ox = center.x - p.x;
                        float oy = center.y - p.y;
                        float dist = Mathf.Sqrt(ox * ox + oy * oy);
                        if (dist >= _radius) continue;

                        // Tilt away from the mover, more the closer it is. The sideways push eases in over
                        // one cell width so grass directly above or below the mover stays upright instead
                        // of flipping left/right as the mover passes.
                        float falloff = 1f - dist / _radius;
                        float away = Mathf.Clamp(ox / cellSize, -1f, 1f);
                        float degrees = away * falloff * _maxLeanDegrees;

                        int key = y * width + x;
                        if (!_targets.TryGetValue(key, out float existing) || Mathf.Abs(degrees) > Mathf.Abs(existing))
                        {
                            _targets[key] = degrees; // with several movers, the strongest push wins
                        }
                    }
                }
            }
        }
    }
}
