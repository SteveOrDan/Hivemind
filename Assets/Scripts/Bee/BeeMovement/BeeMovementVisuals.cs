using UnityEngine;

namespace Bee.BeeMovement
{
    /// <summary>
    ///     Drives the bee's movement-based visuals:
    ///       1) flips all sprites to face the direction of travel,
    ///       2) plays the body animation only while the bee is actually moving.
    ///     Direction/speed come from world-position change each frame, so this
    ///     behaves identically on the server and on clients (where the NavMeshAgent
    ///     is off and movement arrives via NetworkTransform).
    /// </summary>
    public class BeeMovementVisuals : MonoBehaviour
    {
        [Tooltip("Head, Body and Stringer renderers — everything that should mirror.")]
        [SerializeField] private SpriteRenderer[] renderers;

        [Tooltip("The Animator on the Body child. Frozen while the bee is still.")]
        [SerializeField] private Animator bodyAnimator;

        [Tooltip("Tick if the art is drawn facing RIGHT; untick if it faces left.")]
        [SerializeField] private bool artFacesRight = true;

        [Tooltip("Min speed (units/sec) counted as 'moving'. Stops flicker when idle.")]
        [SerializeField] private float moveThreshold = 0.05f;

        private Vector3 _lastPosition;
        private bool _facingRight;

        private void Awake() => _facingRight = artFacesRight;

        private void OnEnable()
        {
            _lastPosition = transform.position;
            ApplyFlip();
        }

        private void Update()
        {
            var pos = transform.position;
            var velocity = (pos - _lastPosition) / Mathf.Max(Time.deltaTime, 1e-5f);
            _lastPosition = pos;

            // Facing: only on a clear horizontal component.
            if (velocity.x > moveThreshold) SetFacing(true);
            else if (velocity.x < -moveThreshold) SetFacing(false);

            // Animate only while moving (any direction); freeze when still.
            if (bodyAnimator != null)
            {
                var moving = velocity.sqrMagnitude > moveThreshold * moveThreshold;
                bodyAnimator.speed = moving ? 1f : 0f;
            }
        }

        private void SetFacing(bool faceRight)
        {
            if (faceRight == _facingRight) return;
            _facingRight = faceRight;
            ApplyFlip();
        }

        private void ApplyFlip()
        {
            var flip = _facingRight != artFacesRight;
            if (renderers == null) return;
            foreach (var r in renderers)
                if (r != null) r.flipX = flip;
        }
    }
}