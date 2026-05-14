using Bee.BeeMovement;
using UnityEngine;

namespace Bee.BeeState
{
    /// <summary>
    ///     Agente di movimento dedicato alla regina.
    ///     Responsabilita:
    ///     - vagare autonomamente nella NavMesh dell'alveare
    ///     - raggiungere una destinazione precisa quando la regina deve svolgere un compito
    ///     - fermarsi quando la regina dorme o entra in idle
    ///     - evitare la complessita del BeeAgent usato dalle api comuni
    /// </summary>
    [RequireComponent(typeof(BeeMovement.BeeMovement))]
    public class QueenBeeAgent : MonoBehaviour
    {
        [SerializeField] private HiveNavMesh hiveNavMesh;
        private bool _isInitialised;
        private bool _isSleeping;
        private BeeMovement.BeeMovement _movement;

        private BeeStateMachine _stateMachine;
        private BeeWander _wander;

        // True quando l'agente e pronto a ricevere comandi di movimento.
        public bool IsReady => _isInitialised && hiveNavMesh != null;

        // Stato corrente dell'agente della regina.
        public BeeState CurrentState => _stateMachine.Current;

        // True quando la regina ha raggiunto la destinazione assegnata.
        public bool HasReachedDestination =>
            _stateMachine.Current == BeeState.MovingToTarget && _movement.HasReachedDestination;

        private void Awake()
        {
            _movement = GetComponent<BeeMovement.BeeMovement>();
            _stateMachine = new BeeStateMachine();
            _wander = new BeeWander();

            // Debug.Log($"[QueenBeeAgent] Awake on {name}. BeeMovement found: {_movement != null}, HiveNavMesh preassigned: {hiveNavMesh != null}");
        }

        private void Start()
        {
            if (hiveNavMesh == null)
                hiveNavMesh = FindAnyObjectByType<HiveNavMesh>();

            // Debug.Log($"[QueenBeeAgent] Start on {name}. HiveNavMesh resolved: {hiveNavMesh != null}");

            if (hiveNavMesh == null)
            {
                Debug.LogError("[QueenBeeAgent] No HiveNavMesh found in scene. Queen will not wander.");
                return;
            }

            _wander.Initialise(hiveNavMesh);
            _isInitialised = true;
            // Debug.Log($"[QueenBeeAgent] {name} initialised successfully. CurrentState: {_stateMachine.Current}");
        }

        private void Update()
        {
            if (_isSleeping) return;

            switch (_stateMachine.Current)
            {
                case BeeState.Idle: break;
                case BeeState.Wander: UpdateWander(); break;
                case BeeState.MovingToTarget: UpdateMovingToTarget(); break;
            }
        }

        // Avvia il wandering autonomo della regina.
        public void StartWandering()
        {
            // Debug.Log($"[QueenBeeAgent] {name} StartWandering requested. IsReady: {IsReady}, IsSleeping: {_isSleeping}");

            if (!IsReady)
            {
                Debug.LogWarning($"[QueenBeeAgent] {name} cannot start wandering because agent is not ready.");
                return;
            }

            _stateMachine.TransitionTo(BeeState.Wander);
            _wander.PickNewRoamTarget(hiveNavMesh);
            // Debug.Log($"[QueenBeeAgent] {name} picked new wander target: {_wander.RoamTarget}");
            _movement.SetDestination(_wander.RoamTarget);
        }

        // Invia la regina verso una destinazione precisa nella NavMesh.
        public void SetDestination(Vector3 worldPos)
        {
            // Debug.Log($"[QueenBeeAgent] {name} SetDestination requested. Target: {worldPos}, IsReady: {IsReady}, IsSleeping: {_isSleeping}");

            if (!IsReady)
            {
                Debug.LogWarning($"[QueenBeeAgent] {name} cannot set destination because agent is not ready.");
                return;
            }

            _movement.SetDestination(worldPos);
            _stateMachine.TransitionTo(BeeState.MovingToTarget);
            // Debug.Log($"[QueenBeeAgent] {name} is now moving to target {worldPos}. HasReachedDestination: {_movement.HasReachedDestination}");
        }

        // Ferma la regina senza assegnarle nuove destinazioni.
        public void SetIdle()
        {
            // Debug.Log($"[QueenBeeAgent] {name} SetIdle requested. PreviousState: {_stateMachine.Current}");
            _movement.Stop();
            _stateMachine.TransitionTo(BeeState.Idle);
            // Debug.Log($"[QueenBeeAgent] {name} is now idle.");
        }

        // Ferma la regina e la riallinea esattamente su una posizione precisa della navmesh.
        public void SnapToPositionAndIdle(Vector3 worldPosition)
        {
            // Debug.Log($"[QueenBeeAgent] {name} SnapToPositionAndIdle requested. Target: {worldPosition}");
            _movement.WarpToPosition(worldPosition);
            _stateMachine.TransitionTo(BeeState.Idle);
            // Debug.Log($"[QueenBeeAgent] {name} snapped to {worldPosition} and is now idle.");
        }

        // Sospende o riattiva il movimento della regina durante il sonno.
        public void SetSleeping(bool isSleeping)
        {
            // Debug.Log($"[QueenBeeAgent] {name} SetSleeping requested. CurrentSleeping: {_isSleeping}, NewSleeping: {isSleeping}");

            if (_isSleeping == isSleeping) return;

            _isSleeping = isSleeping;

            if (_isSleeping)
            {
                // Debug.Log($"[QueenBeeAgent] {name} is going to sleep. Stopping movement.");
                _movement.Stop();
                return;
            }

            // Debug.Log($"[QueenBeeAgent] {name} woke up. Resuming wandering.");
            StartWandering();
        }

        // Gestisce il wandering randomico della regina.
        private void UpdateWander()
        {
            var phaseBefore = _wander.Phase;
            _wander.Tick(Time.deltaTime, hiveNavMesh);

            if (phaseBefore == WanderPhase.Idling && _wander.Phase == WanderPhase.Roaming)
            {
                // Debug.Log($"[QueenBeeAgent] {name} wander phase changed Idling -> Roaming. New target: {_wander.RoamTarget}");
                _movement.SetDestination(_wander.RoamTarget);
                return;
            }

            if (_wander.Phase == WanderPhase.Roaming && _movement.HasReachedDestination)
            {
                // Debug.Log($"[QueenBeeAgent] {name} reached wander target {_wander.RoamTarget}. Stopping and notifying BeeWander.");
                _wander.NotifyArrivedAtRoamTarget();
                _movement.Stop();
            }
        }

        // Durante il tragitto verso un target esplicito non interrompiamo il movimento
        // basandoci su BeeMovement.HasReachedDestination, perche con NavMeshPlus il
        // remainingDistance puo risultare poco affidabile. La regina viene fermata
        // solo da QueenBee quando la distanza reale dal target e abbastanza piccola.
        private void UpdateMovingToTarget()
        {
            // No-op intenzionale: il controllo di arrivo reale viene gestito da QueenBee.
        }
    }
}