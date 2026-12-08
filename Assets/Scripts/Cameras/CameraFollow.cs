using UnityEngine;

namespace Cameras
{
    /// <summary>
    /// Smoothly follows a target. The smoothed position is kept separately from the position actually
    /// given to the camera, which is snapped to the art's pixel grid; without the snap, pixel art
    /// shimmers and shows hairline gaps between tiles while the camera moves.
    /// </summary>
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [Tooltip("World-space offset from the target, e.g. to nudge the player off-center.")]
        [SerializeField] private Vector2 _offset;
        [Tooltip("Roughly how long the camera takes to catch up. 0 = locked to the target.")]
        [SerializeField, Min(0f)] private float _smoothTime = 0.12f;
        [Tooltip("Snap the camera to this many pixels per world unit (match your ground sprites' PPU). 0 = no snapping.")]
        [SerializeField, Min(0)] private int _snapPixelsPerUnit = 16;

        private Vector3 _smoothed;
        private Vector3 _velocity;

        private void Start()
        {
            _smoothed = _target != null ? Goal() : transform.position;
            ApplyPosition();
        }

        // LateUpdate runs after everything has moved this frame, so the camera never lags a frame behind.
        private void LateUpdate()
        {
            if (_target == null) return;

            _smoothed = Vector3.SmoothDamp(_smoothed, Goal(), ref _velocity, _smoothTime);
            ApplyPosition();
        }

        // Keep the camera's own Z so it stays in front of the scene.
        private Vector3 Goal() =>
            new Vector3(_target.position.x + _offset.x, _target.position.y + _offset.y, transform.position.z);

        private void ApplyPosition()
        {
            Vector3 p = _smoothed;
            if (_snapPixelsPerUnit > 0)
            {
                p.x = Mathf.Round(p.x * _snapPixelsPerUnit) / _snapPixelsPerUnit;
                p.y = Mathf.Round(p.y * _snapPixelsPerUnit) / _snapPixelsPerUnit;
            }
            transform.position = p;
        }
    }
}
