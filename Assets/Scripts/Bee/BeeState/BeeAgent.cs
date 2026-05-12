using UnityEngine;

namespace Bees
{
    [RequireComponent(typeof(BeeMovement))]
    public class BeeAgent : MonoBehaviour
    {
        [SerializeField] private HiveNavMesh hiveNavMesh;

        private BeeStateMachine _stateMachine;
        private BeeWander _wander;
        private BeeMovement _movement;
        private bool _isSleeping;
        private bool _isInitialised;

        public bool IsReady => _isInitialised && hiveNavMesh != null;
        public BeeState CurrentState => _stateMachine.Current;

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
                Debug.LogError("[BeeAgent] No HiveNavMesh found in scene. Bee will not wander.");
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
                case BeeState.Idle: break;
                case BeeState.Wander: UpdateWander(); break;
                case BeeState.MovingToTarget: UpdateMovingToTarget(); break;
            }
        }

        public void SetDestination(Vector3 worldPos)
        {
            _movement.SetDestination(worldPos);
            _stateMachine.TransitionTo(BeeState.MovingToTarget);
        }

        public void ClearDestination()
        {
            _stateMachine.TransitionTo(BeeState.Wander);
            _wander.PickNewRoamTarget(hiveNavMesh);
            _movement.SetDestination(_wander.RoamTarget);
        }

        public void SetIdle()
        {
            _movement.Stop();
            _stateMachine.TransitionTo(BeeState.Idle);
        }

        // Ferma l'ape e la snapppa esattamente su un punto gameplay prima di entrare in idle.
        public void SnapToPositionAndIdle(Vector3 worldPosition)
        {
            _movement.WarpToPosition(worldPosition);
            _stateMachine.TransitionTo(BeeState.Idle);
        }

        public void StartWandering()
        {
            if (!_isInitialised || hiveNavMesh == null)
                return;

            ClearDestination();
        }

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

        private void UpdateMovingToTarget()
        {
            if (!_movement.HasReachedDestination) return;
            ClearDestination();
        }
    }
}
