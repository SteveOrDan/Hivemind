using Bee.BeeMovement;
using UnityEngine;

namespace Bee.BeeState
{
    public enum WanderPhase
    {
        Roaming,
        Idling
    }

    /// <summary>
    ///     Two-phase autonomous wander logic for a bee with no assigned task.
    ///     Roaming — the bee has a random destination somewhere on the NavMesh and is
    ///     navigating toward it. BeeAgent drives the actual NavMeshAgent;
    ///     BeeWander just holds the target and current phase.
    ///     Idling  — the bee has arrived and pauses for a short duration before
    ///     picking a new roam target and switching back to Roaming.
    ///     This is a pure logic class — no MonoBehaviour, no Unity lifecycle.
    ///     BeeAgent owns and drives it each Update.
    /// </summary>
    public class BeeWander
    {
        private readonly float _idleMaxDuration;

        // ─── Tuning ────────────────────────────────────────────────────────

        private readonly float _idleMinDuration;

        private float _idleTimer;

        /// <param name="idleMinDuration">Minimum seconds the bee pauses after reaching a roam target.</param>
        /// <param name="idleMaxDuration">Maximum seconds the bee pauses after reaching a roam target.</param>
        public BeeWander(float idleMinDuration = 0.5f, float idleMaxDuration = 3f)
        {
            _idleMinDuration = idleMinDuration;
            _idleMaxDuration = idleMaxDuration;
        }
        // ─── Public state ──────────────────────────────────────────────────

        public WanderPhase Phase { get; private set; } = WanderPhase.Roaming;
        public Vector3 RoamTarget { get; private set; }

        // ─── Public API ────────────────────────────────────────────────────

        /// <summary>
        ///     Picks the first roam target. Call once after HiveNavMesh is ready.
        ///     Separated from the constructor so the NavMesh is guaranteed baked.
        /// </summary>
        public void Initialise(HiveNavMesh hiveNavMesh)
        {
            PickNewRoamTarget(hiveNavMesh);
        }

        /// <summary>
        ///     Drives the Idling phase. Counts down the idle timer and transitions
        ///     to Roaming when it expires. No-op while Roaming.
        /// </summary>
        public void Tick(float deltaTime, HiveNavMesh hiveNavMesh)
        {
            if (Phase != WanderPhase.Idling) return;

            _idleTimer -= deltaTime;
            if (_idleTimer <= 0f)
                PickNewRoamTarget(hiveNavMesh);
        }

        /// <summary>
        ///     Called by BeeAgent when the bee arrives at the current RoamTarget.
        ///     Switches to Idling and resets the idle timer.
        /// </summary>
        public void NotifyArrivedAtRoamTarget()
        {
            Phase = WanderPhase.Idling;
            _idleTimer = Random.Range(_idleMinDuration, _idleMaxDuration);
        }

        /// <summary>
        ///     Picks a new random roam target from the NavMesh and switches to Roaming.
        ///     Also called by BeeAgent if the current target becomes unreachable.
        /// </summary>
        public void PickNewRoamTarget(HiveNavMesh hiveNavMesh)
        {
            RoamTarget = hiveNavMesh.SampleRandomPosition();
            Phase = WanderPhase.Roaming;
        }
    }
}