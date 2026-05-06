using UnityEngine;

namespace Bees
{
    /// <summary>
    /// Top-level MonoBehaviour for a single bee.
    ///
    /// Owns the state machine, wander logic, and movement component.
    /// Drives all subsystems from Update() based on current state.
    ///
    /// Public API:
    ///   SetDestination(worldPos)  — bee navigates to a world-space position
    ///   ClearDestination()        — bee returns to autonomous wandering
    ///
    /// Wander has two internal phases (see BeeWander):
    ///   Roaming — agent follows a random NavMesh point anywhere in the hive
    ///   Idling  — brief pause on arrival before picking a new roam target
    ///
    /// Adding new behaviours: add an enum value to BeeState, add a case in
    /// Update(), and write a focused class for the logic (like BeeWander).
    /// </summary>
    [RequireComponent(typeof(BeeMovement))]
    public class BeeAgent : MonoBehaviour
    {
        [SerializeField] private HiveNavMesh hiveNavMesh;

        // ─── Subsystems ────────────────────────────────────────────────────

        private BeeStateMachine _stateMachine;
        private BeeWander       _wander;
        private BeeMovement     _movement;
        private bool            _isSleeping;
        private bool            _isInitialised;

        // True quando l'agente ha trovato la NavMesh di scena ed e pronto a ricevere ordini di movimento.
        public bool IsReady => _isInitialised && hiveNavMesh != null;

        // Stato comportamentale corrente dell'agente, utile per verificare dall'esterno
        // se il movimento reale e allineato all'azione logica dell'ape.
        public BeeState CurrentState => _stateMachine.Current;

        // ─── Unity lifecycle ───────────────────────────────────────────────

        private void Awake()
        {
            _movement     = GetComponent<BeeMovement>();
            _stateMachine = new BeeStateMachine();
            _wander       = new BeeWander();
        }

        private void Start()
        {
            // HiveNavMesh can't be wired in the prefab since it is a scene object,
            // so we find it at runtime if it wasn't manually assigned.
            if (hiveNavMesh == null)
                hiveNavMesh = FindAnyObjectByType<HiveNavMesh>();

            if (hiveNavMesh == null)
            {
                Debug.LogError("[BeeAgent] No HiveNavMesh found in scene. Bee will not wander.");
                return;
            }

            // Initialise wander after Start so the NavMesh is guaranteed baked.
            _wander.Initialise(hiveNavMesh);
            _isInitialised = true;
        }

        private void Update()
        {
            // Durante il sonno il wandering viene sospeso del tutto.
            if (_isSleeping) return;

            switch (_stateMachine.Current)
            {
                case BeeState.Idle:           break;
                case BeeState.Wander:         UpdateWander();         break;
                case BeeState.MovingToTarget: UpdateMovingToTarget(); break;
            }
        }

        // ─── Public API ────────────────────────────────────────────────────

        /// <summary>
        /// Assigns a task destination in world space. The bee navigates there,
        /// then returns to wandering on arrival.
        /// </summary>
        public void SetDestination(Vector3 worldPos)
        {
            _movement.SetDestination(worldPos);
            _stateMachine.TransitionTo(BeeState.MovingToTarget);
        }

        /// <summary>Cancels any active task and returns the bee to wandering.</summary>
        public void ClearDestination()
        {
            _stateMachine.TransitionTo(BeeState.Wander);

            // Pick a fresh roam target so the bee doesn't stand still after a task.
            _wander.PickNewRoamTarget(hiveNavMesh);
            _movement.SetDestination(_wander.RoamTarget);
        }

        /// <summary>
        /// Entra nello stato di idle fermando il movimento e sospendendo il wandering automatico.
        /// Utile per azioni "burocratiche" che non devono far muovere fisicamente l'ape.
        /// </summary>
        public void SetIdle()
        {
            _movement.Stop();
            _stateMachine.TransitionTo(BeeState.Idle);
        }

        /// <summary>
        /// Riattiva esplicitamente il wandering automatico dell'ape.
        /// </summary>
        public void StartWandering()
        {
            if (!_isInitialised || hiveNavMesh == null)
                return;

            ClearDestination();
        }

        /// <summary>
        /// Sospende o riattiva il comportamento autonomo dell'ape.
        /// Quando dorme l'agente si ferma immediatamente; al risveglio torna a vagare.
        /// </summary>
        public void SetSleeping(bool isSleeping)
        {
            if (_isSleeping == isSleeping) return;

            _isSleeping = isSleeping;

            if (_isSleeping)
            {
                _movement.Stop();
                return;
            }

            if (!_isInitialised || hiveNavMesh == null)
                return;

            StartWandering();
        }

        // ─── State handlers ────────────────────────────────────────────────

        private void UpdateWander()
        {
            // Cache the phase before ticking so we can detect transitions.
            WanderPhase phaseBefore = _wander.Phase;
            _wander.Tick(Time.deltaTime, hiveNavMesh);

            // If Tick() just transitioned Idling → Roaming, send the agent
            // to the newly chosen roam target immediately.
            if (phaseBefore == WanderPhase.Idling && _wander.Phase == WanderPhase.Roaming)
            {
                _movement.SetDestination(_wander.RoamTarget);
                return;
            }

            // While Roaming: check for arrival and transition to Idling.
            if (_wander.Phase == WanderPhase.Roaming && _movement.HasReachedDestination)
            {
                _wander.NotifyArrivedAtRoamTarget();
                _movement.Stop();
            }

            // While Idling: nothing to drive — timer runs inside Tick().
        }

        private void UpdateMovingToTarget()
        {
            if (!_movement.HasReachedDestination) return;

            // Arrived at task destination — return to wandering.
            ClearDestination();
        }
    }
}
