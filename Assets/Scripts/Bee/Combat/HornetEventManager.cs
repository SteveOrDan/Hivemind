using System;
using System.Collections;
using EditSystem.NurseryEditMode;
using Unity.Netcode;
using UnityEngine;

namespace Bee.Combat
{
    /// <summary>
    ///     Owns the Hornet event lifecycle. Server-authoritative.
    ///     Triggers (scripted) on Summer day 6, warns players, waits the prep
    ///     window, then spawns the hornet just off-screen on the side of the
    ///     target nursery. Auto-sends soldier bees, scales difficulty by player
    ///     count, and ends the event when the hornet dies or leaves.
    ///
    ///     Put this on a scene GameObject that has a NetworkObject (like the
    ///     TimeManager object).
    /// </summary>
    public class HornetEventManager : NetworkBehaviour
    {
        public static HornetEventManager Instance { get; private set; }

        [Header("Hornet")]
        [Tooltip("Prefab with GiantHornet + NetworkObject + NetworkTransform. Must be in the NetworkPrefabs list.")]
        [SerializeField] private GameObject hornetPrefab;

        [Header("Trigger (scripted)")]
        [Tooltip("0=Spring, 1=Summer, 2=Autumn, 3=Winter.")]
        [SerializeField] private int triggerSeasonIndex = 1;

        [Tooltip("Which day within that season (1-based). 6 = sixth day of summer.")]
        [SerializeField] private int triggerDayInSeason = 6;

        [Tooltip("Warning lead time (seconds) before the hornet arrives, so players can prepare.")]
        [SerializeField] private float warningSeconds = 20f;

        [Header("Difficulty")]
        [Tooltip("Base aggression needed to defeat the hornet with 1 player.")]
        [SerializeField] private float aggressionBase = 2000f;

        [Tooltip("Threshold = aggressionBase * players^exponent. 1.25 per the design.")]
        [SerializeField] private float playerScaleExponent = 1.25f;

        [Header("Spawn placement")]
        [Tooltip("How far outside the target nursery (toward screen edge) the hornet appears.")]
        [SerializeField] private float offscreenDistance = 14f;

        public bool EventActive { get; private set; }
        private GiantHornet _activeHornet;

        // UI hooks (fire on all peers).
        public static event Action<float> OnWarning; // prep seconds remaining
        public static event Action OnHornetArrived;
        public static event Action OnEventEnded;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer && TimeManager.Instance != null)
                TimeManager.Instance.OnDayChanged += HandleDayChanged;

            GiantHornet.OnDefeated += HandleHornetGone;
            GiantHornet.OnLeft += HandleHornetGone;
        }

        public override void OnNetworkDespawn()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;

            GiantHornet.OnDefeated -= HandleHornetGone;
            GiantHornet.OnLeft -= HandleHornetGone;

            // This object outlives the session: an event cut short must not block the next one.
            StopAllCoroutines();
            _activeHornet = null;
            EventActive = false;
        }

        private void HandleDayChanged(int newDay)
        {
            if (!IsServer || EventActive) return;

            var tm = TimeManager.Instance;
            if (tm == null || tm.CurrentSeasonIndex != triggerSeasonIndex) return;

            var dayInSeason = tm.CurrentDayOfYear % tm.DaysPerSeason + 1; // 1-based
            if (dayInSeason == triggerDayInSeason)
                StartCoroutine(WarnThenSpawn());
        }

        /// <summary>Debug / testing: start the event immediately (server).</summary>
        public void ForceStart()
        {
            if (IsServer && !EventActive) StartCoroutine(WarnThenSpawn());
        }

        private IEnumerator WarnThenSpawn()
        {
            EventActive = true;
            FireWarningClientRpc(warningSeconds);

            // Scaled wait so pausing / time-scale affects the countdown too.
            var t = 0f;
            while (t < warningSeconds)
            {
                t += Time.deltaTime;
                yield return null;
            }

            SpawnHornet();
        }

        private void SpawnHornet()
        {
            if (hornetPrefab == null)
            {
                Debug.LogError("[HornetEvent] hornetPrefab is not assigned.");
                EndEvent();
                return;
            }

            var center = ComputeHiveCenter();
            var target = FindTargetNursery(center);

            Vector3 dir;
            Vector3 spawnPos;
            if (target != null)
            {
                dir = target.transform.position - center;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.up;
                dir.Normalize();
                spawnPos = target.transform.position + dir * offscreenDistance;
            }
            else
            {
                dir = Vector3.up;
                spawnPos = center + dir * offscreenDistance;
            }

            var go = Instantiate(hornetPrefab, spawnPos, Quaternion.identity);
            var netObj = go.GetComponent<NetworkObject>();
            if (netObj != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && !netObj.IsSpawned)
                netObj.Spawn(true);

            _activeHornet = go.GetComponent<GiantHornet>();
            if (_activeHornet != null)
            {
                var threshold = aggressionBase * Mathf.Pow(Mathf.Max(1, PlayerCount()), playerScaleExponent);
                _activeHornet.ServerInitialize(threshold, dir); // leave back the way it came
            }
            CommandAllBees();
            NotifyArrivedClientRpc();
        }

        private int PlayerCount()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                return Mathf.Max(1, NetworkManager.Singleton.ConnectedClientsIds.Count);
            return 1;
        }

        /// <summary>Send one bee to fight (server). Use the RPC below from clients.</summary>
        /// <summary>Toggle a bee in/out of the fight (server). The server is the
        /// authority on whether it's currently engaged, so clients just request this.</summary>
        public void ToggleBeeFight(Bee bee)
        {
            if (!IsServer || bee == null || _activeHornet == null) return;

            var combat = bee.GetComponent<BeeCombat>();
            if (combat == null) return;

            if (combat.IsEngaged) combat.Disengage();
            else combat.Engage(_activeHornet);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void RequestToggleBeeServerRpc(ulong beeNetworkObjectId)
        {
            if (!IsServer || _activeHornet == null) return;
            if (NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(beeNetworkObjectId, out var no))
            {
                var bee = no.GetComponent<Bee>();
                if (bee != null) ToggleBeeFight(bee);
            }
        }

        private void HandleHornetGone(GiantHornet h)
        {
            if (h == _activeHornet) EndEvent();
        }

        private void EndEvent()
        {
            // Release any bees still fighting so none get stuck in combat mode.
            if (BeeManager.Instance != null)
                foreach (var bee in BeeManager.Instance.LivingBees)
                {
                    if (bee == null) continue;
                    var combat = bee.GetComponent<BeeCombat>();
                    if (combat != null) combat.Disengage();
                }

            _activeHornet = null;
            EventActive = false;
            NotifyEndedClientRpc();
        }

        private Nursery FindTargetNursery(Vector3 center)
        {
            if (NurseriesManager.Instance == null) return null;

            Nursery best = null;
            var bestD = float.MaxValue;
            foreach (var n in NurseriesManager.Instance.Nurseries)
            {
                if (n == null) continue;
                var larvae = n.GetCurrentLarvae();
                if (larvae == null || larvae.Count == 0) continue;

                var d = Vector3.SqrMagnitude(n.transform.position - center);
                if (d < bestD) { bestD = d; best = n; }
            }
            return best;
        }

        private Vector3 ComputeHiveCenter()
        {
            if (NurseriesManager.Instance == null || NurseriesManager.Instance.Nurseries.Count == 0)
                return Vector3.zero;

            var sum = Vector3.zero;
            var count = 0;
            foreach (var n in NurseriesManager.Instance.Nurseries)
            {
                if (n == null) continue;
                sum += n.transform.position;
                count++;
            }
            return count > 0 ? sum / count : Vector3.zero;
        }
        
        // Every living bee joins the fight automatically when the hornet arrives.
        // The player can pull individual bees out (and back in) with the toggle key.
        private void CommandAllBees()
        {
            if (BeeManager.Instance == null || _activeHornet == null) return;

            foreach (var bee in BeeManager.Instance.LivingBees)
            {
                if (bee == null) continue;
                var combat = bee.GetComponent<BeeCombat>();
                if (combat != null) combat.Engage(_activeHornet);
            }
        }

        [ClientRpc] private void FireWarningClientRpc(float seconds) => OnWarning?.Invoke(seconds);
        [ClientRpc] private void NotifyArrivedClientRpc() => OnHornetArrived?.Invoke();
        [ClientRpc] private void NotifyEndedClientRpc() => OnEventEnded?.Invoke();
    }
}