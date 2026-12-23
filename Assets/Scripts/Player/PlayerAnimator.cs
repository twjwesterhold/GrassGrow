using UnityEngine;

namespace Player
{
    /// <summary>
    /// Display-only: turns the player's motion into Animator parameters. Movement itself stays in
    /// <see cref="PlayerController"/>; this only reads the Rigidbody2D's velocity.
    ///
    /// Animator parameters it drives: MoveX, MoveY (float, the cardinal direction he is FACING, so it
    /// is kept when he stops) and IsMoving (bool). Left is the right-facing art flipped on the
    /// SpriteRenderer, so the blend tree's left slot can reuse the right clip.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerAnimator : MonoBehaviour
    {
        [Tooltip("The Animator that plays the clips. Defaults to one on this object or a child.")]
        [SerializeField] private Animator _animator;
        [Tooltip("The renderer to mirror when facing left. Defaults to one on this object or a child.")]
        [SerializeField] private SpriteRenderer _renderer;
        [Tooltip("Speed below which he counts as standing still (guards against tiny velocities from physics).")]
        [SerializeField, Min(0f)] private float _movingThreshold = 0.1f;

        private static readonly int MoveX = Animator.StringToHash("MoveX");
        private static readonly int MoveY = Animator.StringToHash("MoveY");
        private static readonly int IsMoving = Animator.StringToHash("IsMoving");

        private Rigidbody2D _body;
        private Vector2 _facing = Vector2.down; // always one of the four cardinal directions

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_renderer == null) _renderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Update()
        {
            // Velocity (not input) so that pushing into a wall plays the idle pose, not a walk on the spot.
            Vector2 velocity = _body.linearVelocity;
            bool moving = velocity.sqrMagnitude > _movingThreshold * _movingThreshold;

            if (moving) _facing = CardinalFacing(velocity, _facing);

            _animator.SetFloat(MoveX, _facing.x);
            _animator.SetFloat(MoveY, _facing.y);
            _animator.SetBool(IsMoving, moving);

            // Only left needs the mirror; up and down have their own art.
            _renderer.flipX = _facing.x < 0f;
        }

        /// <summary>
        /// Picks the dominant axis of the velocity. On a near-tie (walking diagonally) it keeps the axis
        /// he was already facing, so the sprite doesn't flicker between two directions.
        /// </summary>
        private static Vector2 CardinalFacing(Vector2 velocity, Vector2 current)
        {
            float ax = Mathf.Abs(velocity.x);
            float ay = Mathf.Abs(velocity.y);

            bool horizontal;
            if (Mathf.Abs(ax - ay) < 0.2f * Mathf.Max(ax, ay)) horizontal = current.x != 0f;
            else horizontal = ax > ay;

            return horizontal
                ? new Vector2(Mathf.Sign(velocity.x), 0f)
                : new Vector2(0f, Mathf.Sign(velocity.y));
        }
    }
}
