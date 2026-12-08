using UnityEngine;
using UnityEngine.InputSystem;

namespace Player
{
    /// <summary>
    /// Top-down walking. Reads a Move action (Vector2) and drives a Rigidbody2D. Movement is
    /// applied in FixedUpdate so it stays correct once collisions are added.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private InputActionReference _moveAction;
        [SerializeField, Min(0f)] private float _speed = 3f;

        private Rigidbody2D _body;
        private Vector2 _input;

        private void Awake() => _body = GetComponent<Rigidbody2D>();

        // Actions from an asset start disabled; enable/disable them with this component.
        private void OnEnable()
        {
            if (_moveAction != null) _moveAction.action.Enable();
        }

        private void OnDisable()
        {
            if (_moveAction != null) _moveAction.action.Disable();
            _input = Vector2.zero;
        }

        private void Update()
        {
            Vector2 raw = _moveAction != null ? _moveAction.action.ReadValue<Vector2>() : Vector2.zero;
            _input = Vector2.ClampMagnitude(raw, 1f); // diagonals shouldn't be faster than straight lines
        }

        private void FixedUpdate() => _body.linearVelocity = _input * _speed;
    }
}
