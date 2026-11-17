using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using Bee.BeeState;

namespace Bee.Combat
{
    public class BeeCombat : NetworkBehaviour
    {
        [Header("Combat")]
        [SerializeField] private float attackRange = 0.5f;
        [SerializeField] private float repathInterval = 0.25f;

        [Header("Clustering")]
        [Tooltip("Bees hold a spot on a ring around the hornet centre. Min/max ring radius.")]
        [SerializeField] private float ringRadiusMin = 0.25f;
        [SerializeField] private float ringRadiusMax = 0.55f;

        [Header("Attacking visual (vibrate)")]
        [SerializeField] private Transform[] visualParts;
        [SerializeField] private float vibrateAmplitude = 0.04f;

        private readonly NetworkVariable<bool> _netAttacking = new();

        private Bee _bee;
        private BeeAgent _beeAgent;
        private NavMeshAgent _navAgent;
        private bool _locked;
        private GiantHornet _target;
        private Vector3 _slotOffset;
        private float _repathTimer;
        private Vector3[] _visualHome;
        private bool _vibratingApplied;

        public bool IsEngaged => _target != null;

        private void Awake()
        {
            _bee = GetComponent<Bee>();
            _beeAgent = GetComponent<BeeAgent>();
            _navAgent = GetComponent<NavMeshAgent>();

            if (visualParts != null)
            {
                _visualHome = new Vector3[visualParts.Length];
                for (var i = 0; i < visualParts.Length; i++)
                    if (visualParts[i] != null)
                        _visualHome[i] = visualParts[i].localPosition;
            }
        }

        public void Engage(GiantHornet hornet)
        {
            if (!IsServer || hornet == null) return;
            _target = hornet;

            var angle = Random.value * Mathf.PI * 2f;
            var radius = Random.Range(ringRadiusMin, ringRadiusMax);
            _slotOffset = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            _locked = false;

            if (_bee != null) _bee.CombatOverride = true;
        }

        public void Disengage()
        {
            if (!IsServer) return;
            if (_target == null && (_bee == null || !_bee.CombatOverride)) return;

            _target = null;
            _locked = false;
            _netAttacking.Value = false;
            if (_navAgent != null && !_navAgent.enabled) _navAgent.enabled = true; // give movement back

            if (_bee != null)
                _bee.ResumeAfterCombat();
            else if (_beeAgent != null && _beeAgent.enabled)
                _beeAgent.StartWandering();
        }

        private void Update()
        {
            ApplyVibrate(_netAttacking.Value);

            if (!IsServer) return;
            if (_target == null) return;

            if (!_target.IsAlive)
            {
                Disengage();
                return;
            }

            var slot = _target.transform.position + _slotOffset;

            if (_locked)
            {
                // Locked on: ride rigidly with the hornet at our slot and keep
                // dealing damage. No pathing — we follow it wherever it goes.
                transform.position = slot;
                var dmg = _bee != null ? _bee.Aggression : 0f;
                _target.AddAggression(dmg * Time.deltaTime);
                return;
            }

            // Not locked yet: path toward our slot. Lock on once we arrive.
            var dist = Vector3.Distance(transform.position, slot);
            if (dist > attackRange)
            {
                if (_netAttacking.Value) _netAttacking.Value = false;

                _repathTimer -= Time.deltaTime;
                if (_repathTimer <= 0f)
                {
                    _repathTimer = repathInterval;
                    if (_beeAgent != null && _beeAgent.enabled)
                        _beeAgent.SetDestination(slot);
                }
                return;
            }

            // Reached the slot → lock to the hornet (we now drive our own transform).
            _locked = true;
            _netAttacking.Value = true;
            if (_navAgent != null) _navAgent.enabled = false;
        }

        private void ApplyVibrate(bool attacking)
        {
            if (visualParts == null || _visualHome == null) return;

            if (attacking)
            {
                for (var i = 0; i < visualParts.Length; i++)
                {
                    if (visualParts[i] == null) continue;
                    var jitter = new Vector3(
                        Random.Range(-vibrateAmplitude, vibrateAmplitude),
                        Random.Range(-vibrateAmplitude, vibrateAmplitude), 0f);
                    visualParts[i].localPosition = _visualHome[i] + jitter;
                }
                _vibratingApplied = true;
            }
            else if (_vibratingApplied)
            {
                for (var i = 0; i < visualParts.Length; i++)
                    if (visualParts[i] != null)
                        visualParts[i].localPosition = _visualHome[i];
                _vibratingApplied = false;
            }
        }
    }
}