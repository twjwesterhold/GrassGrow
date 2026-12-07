using Rendering;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hud
{
    /// <summary>
    /// Thin scene glue: hands the UIDocument's root to <see cref="TimeControlsView"/>, wires the
    /// buttons to the runner, and pushes the runner's current state into the view each frame.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class TimeControlsHud : MonoBehaviour
    {
        [SerializeField] private GrassRunner _runner;

        private UIDocument _document;
        private TimeControlsView _view;

        private void Awake() => _document = GetComponent<UIDocument>();

        // The UIDocument builds its element tree when it enables, so we query here, not in Awake.
        // If the object is disabled and re-enabled the tree is rebuilt and this runs again.
        private void OnEnable()
        {
            _view = new TimeControlsView(
                _document.rootVisualElement,
                _runner.TogglePause,
                _runner.StepOnce,
                _runner.CycleSpeed);
        }

        private void OnDisable() => _view = null;

        private void Update() => _view?.Refresh(_runner.Paused, _runner.SpeedIndex);
    }
}
