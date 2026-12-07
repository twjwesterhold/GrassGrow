using System;
using UnityEngine.UIElements;

namespace Hud
{
    /// <summary>
    /// Display-only view for the time controls. It knows the element names in TimeControls.uxml,
    /// shows whatever values it's handed, and calls the callbacks it's given. No game logic.
    /// The images live in the USS; this class only toggles classes (icon-play, speed-2, ...).
    /// </summary>
    public sealed class TimeControlsView
    {
        private readonly Button _pauseButton;
        private readonly Button _stepButton;
        private readonly Button _speedButton;

        // Last values shown, so we only touch the UI when something changed.
        private bool _shownPaused;
        private string _shownSpeedClass;
        private bool _hasShown;

        public TimeControlsView(VisualElement root, Action onTogglePause, Action onStep, Action onCycleSpeed)
        {
            _pauseButton = Require<Button>(root, "pause-button");
            _stepButton = Require<Button>(root, "step-button");
            _speedButton = Require<Button>(root, "speed-button");

            _pauseButton.clicked += onTogglePause;
            _stepButton.clicked += onStep;
            _speedButton.clicked += onCycleSpeed;
        }

        /// <param name="speedIndex">0-based speed setting. Shown as speed-1, speed-2, ... classes.</param>
        public void Refresh(bool paused, int speedIndex)
        {
            if (!_hasShown || paused != _shownPaused)
            {
                // The icon shows what clicking will do: play when paused, pause when running.
                _pauseButton.EnableInClassList("icon-play", paused);
                _pauseButton.EnableInClassList("icon-pause", !paused);
                _stepButton.SetEnabled(paused); // single-stepping only makes sense while paused
                _shownPaused = paused;
            }

            string speedClass = $"speed-{speedIndex + 1}";
            if (speedClass != _shownSpeedClass)
            {
                if (_shownSpeedClass != null) _speedButton.RemoveFromClassList(_shownSpeedClass);
                _speedButton.AddToClassList(speedClass);
                _shownSpeedClass = speedClass;
            }

            _hasShown = true;
        }

        private static T Require<T>(VisualElement root, string name) where T : VisualElement
        {
            T element = root.Q<T>(name);
            if (element == null)
                throw new InvalidOperationException($"TimeControls UXML is missing a {typeof(T).Name} named '{name}'.");
            return element;
        }
    }
}
