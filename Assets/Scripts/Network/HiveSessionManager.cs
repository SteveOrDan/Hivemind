using System;
using SaveAndLoad;
using UI.Loading;
using Unity.Netcode;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;

namespace Network
{
    /// <summary>
    /// Owns the full hive exchange lifecycle during a multiplayer session.
    ///
    /// HOST solo flow:
    ///   OnSessionStarted → build tilemapA behind loading screen
    ///
    /// JOIN flow:
    ///   HOST: OnPlayerConnected → show loading screen
    ///         ← client sends hive via ServerRpc
    ///         → build tilemapB → Merge → ReadToHiveData → send back via ClientRpc
    ///         → hide loading screen
    ///   CLIENT: OnJoinAccepted → send hive to host via ServerRpc
    ///           ← host sends merged hive via ClientRpc
    ///           → build tilemapOutput behind loading screen
    ///           → GameManager switches to game
    /// </summary>
    public class HiveSessionManager : NetworkBehaviour
    {
        public static HiveSessionManager Instance { get; private set; }

        [Header("Tilemaps")]
        [SerializeField] private Tilemap tilemapA;
        [SerializeField] private Tilemap tilemapB;
        [SerializeField] private Tilemap tilemapOutput;

        [SerializeField] private HiveLoader hiveLoader;

        // HOST - fires when a client's merged hive has been sent back
        // and the host-side loading screen should close
        public UnityEvent onHostMergeComplete;

        // CLIENT - fires when the merged hive is built and the session is ready
        public UnityEvent<HiveData> onClientReadyToPlay;

        private Action _pendingMergeDone;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            GameManager.Instance.onSessionStarted.AddListener(OnSessionStarted);
            GameManager.Instance.onSessionEnded.AddListener(OnSessionEnded);
            GameLobby.Instance.onJoinAccepted.AddListener(OnJoinAccepted);
            NetworkSessionMonitor.Instance.onPlayerConnected.AddListener(OnPlayerConnected);
        }

        public override void OnDestroy()
        {
            GameManager.Instance.onSessionStarted.RemoveListener(OnSessionStarted);
            GameManager.Instance.onSessionEnded.RemoveListener(OnSessionEnded);
            GameLobby.Instance.onJoinAccepted.RemoveListener(OnJoinAccepted);
            NetworkSessionMonitor.Instance.onPlayerConnected.RemoveListener(OnPlayerConnected);
        }

        // HOST solo - build local hive behind loading screen

        private void OnSessionStarted()
        {
            HiveData hiveData = GameManager.Instance.currentHive;

            if (hiveData == null)
            {
                Debug.LogError("[HiveSessionManager] No hive data in GameManager.");
                return;
            }

            bool buildDone = false;

            LoadingScreen.Instance.Show(
                getProgress: () => hiveLoader.InitProgress,
                isDone: () => buildDone
            );

            tilemapA.ClearAllTiles();

            hiveLoader.Load(hiveData, tilemapA, onComplete: () =>
            {
                buildDone = true;
                Debug.Log("[HiveSessionManager] Local hive built.");
            });
        }

        // CLIENT - send hive to host after being accepted

        private void OnJoinAccepted()
        {
            RegisterAuthIdServerRpc(AuthenticationService.Instance.PlayerId);
            
            HiveData hiveData = GameManager.Instance.currentHive;

            string json = JsonUtility.ToJson(hiveData);

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[HiveSessionManager] Failed to serialize HiveData.");
                return;
            }

            Debug.Log("[HiveSessionManager] Sending hive to host...");
            SubmitHiveServerRpc(json);
        }

        // HOST - a client connected, show loading screen while waiting for hive data

        private void OnPlayerConnected(ulong clientId)
        {
            bool mergeDone = false;

            LoadingScreen.Instance.Show(
                getProgress: () => hiveLoader.InitProgress,
                isDone: () => mergeDone
            );

            _pendingMergeDone = () => mergeDone = true;
        }
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RegisterAuthIdServerRpc(string authId, RpcParams rpcParams = default)
        {
            GameLobby.Instance.RegisterClientLobbyId(rpcParams.Receive.SenderClientId, authId);
        }

        // HOST - receives client hive, builds tilemapB, merges, sends result back

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitHiveServerRpc(string hiveJson, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;

            HiveData clientHive;
            try
            {
                clientHive = JsonUtility.FromJson<HiveData>(hiveJson);
            }
            catch (Exception e)
            {
                Debug.LogError($"[HiveSessionManager] Failed to deserialize HiveData from {senderId}: {e.Message}");
                return;
            }

            Debug.Log($"[HiveSessionManager] Received hive from client {senderId}.");

            tilemapB.ClearAllTiles();

            hiveLoader.Load(clientHive, tilemapB, onComplete: () =>
            {
                HiveMerger.Merge(tilemapA, tilemapB, tilemapOutput);

                HiveData mergedHive = HiveMerger.ReadToHiveData(
                    tilemapOutput,
                    GameManager.Instance.currentHive.id,
                    GameManager.Instance.currentHive.name
                );

                string mergedJson = JsonUtility.ToJson(mergedHive);

                Debug.Log($"[HiveSessionManager] Merge complete, sending to client {senderId}.");

                DeliverMergedHiveClientRpc(mergedJson, senderId);

                _pendingMergeDone?.Invoke();
                _pendingMergeDone = null;

                onHostMergeComplete?.Invoke();
            });
        }

        // CLIENT - receives merged hive, builds tilemapOutput, signals ready to play

        [Rpc(SendTo.ClientsAndHost)]
        private void DeliverMergedHiveClientRpc(string mergedJson, ulong targetClientId)
        {
            if (NetworkManager.Singleton.LocalClientId != targetClientId) return;

            HiveData mergedHive;
            try
            {
                mergedHive = JsonUtility.FromJson<HiveData>(mergedJson);
            }
            catch (Exception e)
            {
                Debug.LogError($"[HiveSessionManager] Failed to deserialize merged HiveData: {e.Message}");
                return;
            }

            Debug.Log("[HiveSessionManager] Merged hive received, building...");

            bool buildDone = false;

            LoadingScreen.Instance.Show(
                getProgress: () => hiveLoader.InitProgress,
                isDone: () => buildDone
            );

            tilemapOutput.ClearAllTiles();

            hiveLoader.Load(mergedHive, tilemapOutput, onComplete: () =>
            {
                buildDone = true;
                Debug.Log("[HiveSessionManager] Merged hive built on client.");
                onClientReadyToPlay?.Invoke(mergedHive);
            });
        }

        // Clear all tilemaps when the session ends

        private void OnSessionEnded()
        {
            tilemapA.ClearAllTiles();
            tilemapB.ClearAllTiles();
            tilemapOutput.ClearAllTiles();

            Debug.Log("[HiveSessionManager] Tilemaps cleared.");
        }
    }
}