using UnityEngine;
using UnityEngine.AI;

namespace Bee.BeeMovement
{
    /// <summary>
    ///     Wraps NavMeshAgent for 2D side-view movement.
    ///     Responsibilities:
    ///     - Disables NavMeshAgent's built-in rotation and up-axis updates,
    ///     which would rotate the bee off the XY plane in a 2D game.
    ///     - Exposes a clean SetDestination() with the Y-axis drift fix required
    ///     by NavMeshPlus (agents can stall when moving purely vertically).
    ///     - Exposes HasReachedDestination so BeeAgent can react on arrival.
    ///     BeeAgent owns this component and calls SetDestination / ClearDestination.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class BeeMovement : MonoBehaviour
    {
        // Minimal X drift applied when the bee moves almost purely vertically.
        // Required by NavMeshPlus to prevent agents stalling on the Y axis.
        private const float AgentDrift = 0.0001f;

        private const float MaxRecoveryDistance = 1000f;

        [Header("Movement")] [SerializeField] private float speed = 2f;

        [SerializeField] private float stoppingDistance = 0.15f;

        private NavMeshAgent _agent;
        private float _beeSpeedMultiplier = 1f;
        private Vector3? _destination;
        private bool _needsRepath;

        /// <summary>True when the agent has reached its current destination.</summary>
        public bool HasReachedDestination =>
            !_needsRepath &&
            _agent.isOnNavMesh &&
            !_agent.pathPending &&
            _agent.remainingDistance <= _agent.stoppingDistance;

        // ─── Unity lifecycle ───────────────────────────────────────────────

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();

            // Essential for 2D: prevent the agent rotating the GameObject
            // away from the camera or drifting off the XY plane.
            _agent.updateRotation = false;
            _agent.updateUpAxis = false;

            _agent.speed = speed;
            _agent.stoppingDistance = stoppingDistance;

            // NavMesh operates in 3D; constrain movement to the XY plane.
            _agent.baseOffset = 0f;
        }

        private void Update()
        {
            if (_destination == null || !_agent.enabled) return;

            if (!_agent.isOnNavMesh)
            {
                // Hive edits rebake the NavMesh, which drops every path, and may delete the floor
                // under the bee. Finds nothing until the bake is done, so this retries every frame.
                _needsRepath = true;
                if (NavMesh.SamplePosition(transform.position, out var hit, MaxRecoveryDistance, NavMesh.AllAreas))
                    _agent.Warp(hit.position);
            }

            if (_needsRepath && _agent.isOnNavMesh) SetDestination(_destination.Value);
        }

        // ─── Public API ────────────────────────────────────────────────────

        /// <summary>
        ///     Multiplies the base inspector speed by <paramref name="multiplier" />.
        ///     Call this after Awake (e.g. from BeeController.Initialize) so the
        ///     base speed is already set before we scale it.
        /// </summary>
        public void ApplySpeedMultiplier(float multiplier)
        {
            _beeSpeedMultiplier = multiplier;
            RefreshAgentSpeed();
        }

        /// <summary>
        ///     Sends the agent to <paramref name="worldPosition" />.
        ///     Applies a minimal X drift when the target is almost directly above
        ///     or below to prevent the NavMeshPlus vertical-axis stall bug.
        /// </summary>
        public void SetDestination(Vector3 worldPosition)
        {
            var dest = worldPosition;

            if (Mathf.Abs(transform.position.x - dest.x) < AgentDrift)
                dest.x += AgentDrift;

            _destination = dest;
            _needsRepath = !_agent.isOnNavMesh; // Update recovers first
            if (!_needsRepath) _agent.SetDestination(dest);
        }

        /// <summary>Stops the agent in place and clears its current path.</summary>
        public void Stop()
        {
            _destination = null;
            _needsRepath = false;
            if (_agent.isOnNavMesh) _agent.ResetPath();
            _agent.velocity = Vector3.zero;
        }

        /// <summary>
        ///     Allinea in modo robusto sia il transform sia il NavMeshAgent a una posizione precisa.
        ///     Utile quando un'entita deve "snapparsi" su un punto gameplay senza lasciare
        ///     l'agent desincronizzato dal transform.
        /// </summary>
        public void WarpToPosition(Vector3 worldPosition)
        {
            _destination = null;
            _needsRepath = false;
            if (_agent.isOnNavMesh) _agent.ResetPath();
            _agent.velocity = Vector3.zero;
            _agent.Warp(worldPosition);
            transform.position = worldPosition;
        }

        // Aggiorna la velocita reale del NavMeshAgent combinando:
        // - velocita base del prefab
        // - moltiplicatore stat dell'ape
        private void RefreshAgentSpeed()
        {
            _agent.speed = speed * _beeSpeedMultiplier;
        }
    }
}