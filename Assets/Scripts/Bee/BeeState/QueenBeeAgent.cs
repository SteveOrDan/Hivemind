using UnityEngine;

namespace Bees
{
    /// <summary>
    /// Agente di movimento dedicato alla regina.
    ///
    /// Responsabilita:
    /// - vagare autonomamente nella NavMesh dell'alveare
    /// - raggiungere una destinazione precisa quando la regina deve svolgere un compito
    /// - fermarsi quando la regina dorme o entra in idle
    /// - evitare la complessita del BeeAgent usato dalle api comuni
    /// </summary>
    [RequireComponent(typeof(BeeMovement))]
    public class QueenBeeAgent : MonoBehaviour
    {
        [SerializeField] private HiveNavMesh hiveNavMesh;

        private BeeStateMachine _stateMachine;
        private BeeWander _wander;
        private BeeMovement _movement;
        private bool _isSleeping;
        private bool _isInitialised;

        // True quando l'agente e pronto a ricevere comandi di movimento.
        public bool IsReady => _isInitialised && hiveNavMesh != null;

        // Stato corrente dell'agente della regina.
        public BeeState CurrentState => _stateMachine.Current;

        // True quando la regina ha raggiunto la destinazione assegnata.
        public bool HasReachedDestination => _stateMachine.Current == BeeState.MovingToTarget && _movement.HasReachedDestination;

        private void Awake()
        {
            _movement = GetComponent<BeeMovement>();
            _stateMachine = new BeeStateMachine();
            _wander = new BeeWander();
        }

        private void Start()
        {
            if (hiveNavMesh == null)
                hiveNavMesh = FindAnyObjectByType<HiveNavMesh>();

            if (hiveNavMesh == null)
            {
                Debug.LogError("[QueenBeeAgent] No HiveNavMesh found in scene. Queen will not wander.");
                return;
            }

            _wander.Initialise(hiveNavMesh);
            _isInitialised = true;
        }

        private void Update()
        {
            if (_isSleeping) return;

            switch (_stateMachine.Current)
            {
                case BeeState.Idle:   break;
                case BeeState.Wander: UpdateWander(); break;
                case BeeState.MovingToTarget: UpdateMovingToTarget(); break;
            }
        }

        // Avvia il wandering autonomo della regina.
        public void StartWandering()
        {
            if (!IsReady)
                return;

            _stateMachine.TransitionTo(BeeState.Wander);
            _wander.PickNewRoamTarget(hiveNavMesh);
            _movement.SetDestination(_wander.RoamTarget);
        }

        // Invia la regina verso una destinazione precisa nella NavMesh.
        public void SetDestination(Vector3 worldPos)
        {
            if (!IsReady)
                return;

            _movement.SetDestination(worldPos);
            _stateMachine.TransitionTo(BeeState.MovingToTarget);
        }

        // Ferma la regina senza assegnarle nuove destinazioni.
        public void SetIdle()
        {
            _movement.Stop();
            _stateMachine.TransitionTo(BeeState.Idle);
        }

        // Sospende o riattiva il movimento della regina durante il sonno.
        public void SetSleeping(bool isSleeping)
        {
            if (_isSleeping == isSleeping) return;

            _isSleeping = isSleeping;

            if (_isSleeping)
            {
                _movement.Stop();
                return;
            }

            StartWandering();
        }

        // Gestisce il wandering randomico della regina.
        private void UpdateWander()
        {
            WanderPhase phaseBefore = _wander.Phase;
            _wander.Tick(Time.deltaTime, hiveNavMesh);

            if (phaseBefore == WanderPhase.Idling && _wander.Phase == WanderPhase.Roaming)
            {
                _movement.SetDestination(_wander.RoamTarget);
                return;
            }

            if (_wander.Phase == WanderPhase.Roaming && _movement.HasReachedDestination)
            {
                _wander.NotifyArrivedAtRoamTarget();
                _movement.Stop();
            }
        }

        // Quando la regina raggiunge la destinazione assegnata si ferma e resta in MovingToTarget
        // finche QueenBee non decide il passo successivo del suo flusso.
        private void UpdateMovingToTarget()
        {
            if (!_movement.HasReachedDestination)
                return;

            _movement.Stop();
        }
    }
}
