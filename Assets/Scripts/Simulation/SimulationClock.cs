using System;

namespace Simulation
{
    /// <summary>
    /// Decides how many simulation steps to run each frame: automatic stepping at a chosen speed,
    /// pausing, and manual single steps. Plain C# (time comes in as a number) so it's easy to test.
    /// </summary>
    public sealed class SimulationClock
    {
        // Safety valve: after a long frame hitch, don't try to "catch up" with dozens of steps.
        private const int MaxStepsPerTick = 8;

        private readonly float[] _stepsPerSecond;
        private int _speedIndex;
        private float _accumulator;
        private int _pendingManualSteps;

        public bool Paused { get; private set; }
        public float StepsPerSecond => _stepsPerSecond[_speedIndex];
        public int SpeedIndex => _speedIndex;

        public SimulationClock(float[] stepsPerSecondPresets, int startIndex = 0)
        {
            if (stepsPerSecondPresets == null || stepsPerSecondPresets.Length == 0)
                throw new ArgumentException("Need at least one speed preset.", nameof(stepsPerSecondPresets));

            foreach (float s in stepsPerSecondPresets)
            {
                if (s <= 0f) throw new ArgumentException("Speeds must be positive.", nameof(stepsPerSecondPresets));
            }

            _stepsPerSecond = (float[])stepsPerSecondPresets.Clone();
            _speedIndex = Math.Clamp(startIndex, 0, _stepsPerSecond.Length - 1);
        }

        public void TogglePause()
        {
            Paused = !Paused;
            _accumulator = 0f; // don't release a burst of steps on resume
        }

        public void CycleSpeed()
        {
            _speedIndex = (_speedIndex + 1) % _stepsPerSecond.Length;
            _accumulator = 0f;
        }

        /// <summary>Requests one step. Only honored while paused; while running, the clock is already stepping.</summary>
        public void RequestStep()
        {
            if (Paused) _pendingManualSteps++;
        }

        /// <summary>Call once per frame. Returns how many times to call Step() right now.</summary>
        public int Tick(float deltaTime)
        {
            int steps = _pendingManualSteps;
            _pendingManualSteps = 0;

            if (!Paused)
            {
                _accumulator += deltaTime;
                float interval = 1f / StepsPerSecond;
                while (_accumulator >= interval)
                {
                    _accumulator -= interval;
                    steps++;
                }
            }

            if (steps > MaxStepsPerTick)
            {
                steps = MaxStepsPerTick;
                _accumulator = 0f;
            }
            return steps;
        }
    }
}
