using System;
using EditSystem.NurseryEditMode;
using Unity.Netcode;
using UnityEngine;

namespace Bee.Combat
{
    /// <summary>
    ///     The Giant Hornet boss. Server-authoritative simulation; position is
    ///     replicated to clients via NetworkTransform.
    ///
    ///     Lifecycle: spawns off-screen → moves to the nearest nursery that still
    ///     has larvae → strikes one larva per interval → retargets when that nursery
    ///     is empty → leaves (ending the event) when no larvae remain in the hive.
    ///     It dies when attacking bees have fed in enough Aggression to reach the
    ///     scaled threshold.
    /// </summary>
    public class GiantHornet : NetworkBehaviour
    {
        public enum HornetPhase { Approaching, Striking, Leaving, Dead }

        // Any peer can reach the current hornet (e.g. for proximity visuals).
        public static GiantHornet Active { get; private set; }

        [Header("Visuals")]
        [Tooltip("Drop your hornet sprite onto this SpriteRenderer (or assign Hornet Sprite below).")]
        [SerializeField] private SpriteRenderer hornetRenderer;

        [Tooltip("Optional: assign your hornet sprite here and it's applied on spawn.")]
        [SerializeField] private Sprite hornetSprite;

        [Header("Movement")]
        [Tooltip("World units per second while ARRIVING. Deliberately slow so players have time to react.")]
        [SerializeField] private float moveSpeed = 1.2f;

        [Tooltip("World units per second while LEAVING. Usually faster than moveSpeed so it retreats quickly.")]
        [SerializeField] private float leaveSpeed = 6f;

        [Tooltip("How close (world units) the hornet must be to a nursery to start striking it.")]
        [SerializeField] private float strikeRange = 0.6f;

        [Tooltip("Distance it travels off-screen before despawning when leaving.")]
        [SerializeField] private float leaveDistance = 20f;
        
        

        [Header("Striking")]
        [Tooltip("Seconds between larva kills while striking a nursery.")]
        [SerializeField] private float strikeInterval = 1.5f;

        // ── Networked visible state ───────────────────────────────────────
        private readonly NetworkVariable<float> _netAggression = new();
        private readonly NetworkVariable<float> _netThreshold = new(2000f);
        private readonly NetworkVariable<int> _netPhase = new((int)HornetPhase.Approaching);

        public float Aggression => _netAggression.Value;
        public float Threshold => _netThreshold.Value;
        public float DamageFraction =>
            _netThreshold.Value > 0f ? Mathf.Clamp01(_netAggression.Value / _netThreshold.Value) : 0f;
        public HornetPhase Phase => (HornetPhase)_netPhase.Value;
        public bool IsAlive => Phase != HornetPhase.Dead && Phase != HornetPhase.Leaving;

        // Clients can subscribe for UI updates (health bar, etc.).
        public event Action OnStateChanged;

        // ── Server-only state ─────────────────────────────────────────────
        private Nursery _targetNursery;
        private float _strikeTimer;
        private Vector3 _leaveTarget;

        // Fired on the machine that owns the hornet logic (server) so the
        // HornetEventManager can react. OnSpawned fires on all peers.
        public static event Action<GiantHornet> OnSpawned;
        public static event Action<GiantHornet> OnDefeated;
        public static event Action<GiantHornet> OnLeft;

        /// <summary>Called by the event manager right after Spawn(). Server only.</summary>
        public void ServerInitialize(float threshold, Vector3 leaveDirection)
        {
            if (!IsServer) return;

            _netThreshold.Value = Mathf.Max(1f, threshold);
            _netAggression.Value = 0f;
            _netPhase.Value = (int)HornetPhase.Approaching;

            var dir = leaveDirection.sqrMagnitude > 0.0001f ? leaveDirection.normalized : Vector3.up;
            _leaveTarget = transform.position + dir * leaveDistance;

            RetargetNearestNurseryWithLarvae();
        }

        public override void OnNetworkSpawn()
        {
            Active = this;

            if (hornetSprite != null && hornetRenderer != null)
                hornetRenderer.sprite = hornetSprite;

            _netPhase.OnValueChanged += (prev, next) => OnStateChanged?.Invoke();
            _netAggression.OnValueChanged += (prev, next) => OnStateChanged?.Invoke();

            if (IsServer && _targetNursery == null)
                RetargetNearestNurseryWithLarvae();

            OnSpawned?.Invoke(this);
        }

        public override void OnNetworkDespawn()
        {
            if (Active == this) Active = null;
        }

        /// <summary>Attacking bees feed Aggression in here (server).</summary>
        public void AddAggression(float amount)
        {
            if (!IsServer || amount <= 0f) return;
            if (Phase == HornetPhase.Dead) return;

            _netAggression.Value += amount;
            if (_netAggression.Value >= _netThreshold.Value)
                Die();
        }

        private void Update()
        {
            if (!IsServer) return;

            switch (Phase)
            {
                case HornetPhase.Approaching: TickApproach(); break;
                case HornetPhase.Striking: TickStrike(); break;
                case HornetPhase.Leaving: TickLeave(); break;
            }
        }

        private void TickApproach()
        {
            if (_targetNursery == null)
            {
                RetargetNearestNurseryWithLarvae();
                if (_targetNursery == null) { BeginLeave(); return; }
            }

            var targetPos = _targetNursery.transform.position;
            MoveToward(targetPos, moveSpeed);

            if (Vector3.Distance(transform.position, targetPos) <= strikeRange)
            {
                _strikeTimer = 0f;
                SetPhase(HornetPhase.Striking);
            }
        }

        private void TickStrike()
        {
            if (_targetNursery == null) { RetargetOrLeave(); return; }

            var larvae = _targetNursery.GetCurrentLarvae();
            if (larvae == null || larvae.Count == 0) { RetargetOrLeave(); return; }

            _strikeTimer += Time.deltaTime;
            if (_strikeTimer >= strikeInterval)
            {
                _strikeTimer = 0f;
                KillOneLarva(_targetNursery);
            }
        }

        private void TickLeave()
        {
            MoveToward(_leaveTarget, leaveSpeed);
            if (Vector3.Distance(transform.position, _leaveTarget) <= 0.5f)
            {
                OnLeft?.Invoke(this);
                Despawn();
            }
        }

        private void KillOneLarva(Nursery nursery)
        {
            var larvae = nursery.GetCurrentLarvae();
            for (var i = 0; i < larvae.Count; i++)
            {
                if (larvae[i] == null) continue;
                Destroy(larvae[i].gameObject);
                return;
            }
        }

        private void RetargetOrLeave()
        {
            RetargetNearestNurseryWithLarvae();
            if (_targetNursery == null) BeginLeave();
            else SetPhase(HornetPhase.Approaching);
        }

        private void MoveToward(Vector3 worldPos, float speed)
        {
            var step = speed * Time.deltaTime;
            transform.position = Vector3.MoveTowards(transform.position, worldPos, step);
        }

        private void RetargetNearestNurseryWithLarvae()
        {
            _targetNursery = null;
            if (NurseriesManager.Instance == null) return;

            var best = float.MaxValue;
            foreach (var n in NurseriesManager.Instance.Nurseries)
            {
                if (n == null) continue;
                var larvae = n.GetCurrentLarvae();
                if (larvae == null || larvae.Count == 0) continue;

                var d = Vector3.SqrMagnitude(n.transform.position - transform.position);
                if (d < best) { best = d; _targetNursery = n; }
            }
        }

        private void BeginLeave() => SetPhase(HornetPhase.Leaving);

        private void Die()
        {
            SetPhase(HornetPhase.Dead);
            OnDefeated?.Invoke(this);
            Despawn();
        }

        private void SetPhase(HornetPhase phase)
        {
            if (IsServer) _netPhase.Value = (int)phase;
        }

        private void Despawn()
        {
            if (NetworkObject != null && NetworkObject.IsSpawned)
                NetworkObject.Despawn(true);
            else
                Destroy(gameObject);
        }
    }
}