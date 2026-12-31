using System;
using System.Collections.Generic;
using System.Linq;
using Bee;
using EditSystem.CellEditMode;
using SaveAndLoad;
using Unity.Netcode;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Events;

namespace Network
{
    public class HiveSessionManager : NetworkBehaviour
    {
        [HideInInspector] public UnityEvent onClientReadyToPlay;

        private bool _pendingHiveSubmit;
        public static HiveSessionManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            // No DontDestroyOnLoad: Netcode only spawns it if it is still in its scene after loading
        }

        private void Start()
        {
            GameManager.Instance.onSessionStarted.AddListener(OnSessionStarted);
            GameManager.Instance.onSessionEnded.AddListener(OnSessionEnded);
            GameLobby.Instance.onJoinAccepted.AddListener(OnJoinAccepted);
            NetworkSessionMonitor.Instance.onPlayerConnected.AddListener(OnPlayerConnected);
            NetworkSessionMonitor.Instance.onPlayerDisconnected.AddListener(OnPlayerDisconnected);
        }

        public override void OnDestroy()
        {
            GameManager.Instance.onSessionStarted.RemoveListener(OnSessionStarted);
            GameManager.Instance.onSessionEnded.RemoveListener(OnSessionEnded);
            GameLobby.Instance.onJoinAccepted.RemoveListener(OnJoinAccepted);
            NetworkSessionMonitor.Instance.onPlayerConnected.RemoveListener(OnPlayerConnected);
            NetworkSessionMonitor.Instance.onPlayerDisconnected.RemoveListener(OnPlayerDisconnected);
        }

        private void OnPlayerDisconnected(ulong clientId)
        {
            if (!IsSpawned || !IsServer || NetworkManager.ShutdownInProgress) return;
            if (clientId == NetworkManager.LocalClientId) return;

            if (BeeManager.Instance != null) BeeManager.Instance.RemoveBeesOwnedBy(clientId);
            if (ResourcesManager.Instance != null) ResourcesManager.Instance.UnregisterPlayer(clientId);

            RemoveHiveClientRpc(clientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void RemoveHiveClientRpc(ulong playerId)
        {
            if (HiveLoader.Instance != null) HiveLoader.Instance.RemoveHive(playerId);
        }

        public override void OnNetworkSpawn()
        {
            if (_pendingHiveSubmit)
            {
                _pendingHiveSubmit = false;
                SubmitHive();
            }
        }

        // HOST solo - build local hive behind loading screen

        private void OnSessionStarted() // Used in: Start game as host
        {
            var gameData = GameManager.Instance.currentGameData;

            if (gameData == null)
            {
                Debug.LogError("[HiveSessionManager] No hive data in GameManager.");
                return;
            }

            HiveLoader.Instance.Load(new NetworkHiveData
            {
                playerId = NetworkManager.Singleton.LocalClientId,
                hiveData = gameData.hiveData,
                axialOffset = Vector2Int.zero,
                playerResources = gameData.playerResources
            });
        }

        // CLIENT - send hive to host after being accepted

        private void OnJoinAccepted()
        {
            if (!IsSpawned)
            {
                _pendingHiveSubmit = true;
                return;
            }

            SubmitHive();
        }

        private void SubmitHive()
        {
            RegisterAuthIdServerRpc(AuthenticationService.Instance.PlayerId);

            var hiveData = GameManager.Instance.currentGameData.hiveData;

            var json = JsonUtility.ToJson(hiveData);

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[HiveSessionManager] Failed to serialize HiveData.");
                return;
            }

            // Snapshot delle ape locali catturate in OnClientStarted (prima
            // che la scene sync di Netcode le distrugga). Le inviamo all'host
            // insieme ai dati dell'hive: l'host le rispawna come NetworkObject
            // veri e tutti i peer (incluso questo client) le ricevono indietro
            // come api di rete.
            var pendingBees = BeeManager.Instance != null
                ? BeeManager.Instance.ConsumePendingBeeSnapshots()
                : new List<BeeSnapshotData>();
            var beesJson = JsonUtility.ToJson(new BeeSnapshotListData { snapshots = pendingBees });

            HiveLoader.Instance.DestroyAllHives();
            HiveRegistry.Clear();

            Debug.Log(
                $"[HiveSessionManager] Sending hive to host with {pendingBees.Count} bee snapshot(s)...");
            SubmitHiveServerRpc(json, GameManager.Instance.currentGameData.playerResources, beesJson);
        }

        // HOST - a client connected, show loading screen while waiting for hive data

        private void OnPlayerConnected(ulong clientId)
        {
            // TODO: Fix
            // LoadingScreen.Instance.Show(
            //     getProgress: () => hiveLoader.InitProgress,
            //     isDone: () => mergeDone
            // );
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RegisterAuthIdServerRpc(string authId, RpcParams rpcParams = default)
        {
            GameLobby.Instance.RegisterClientLobbyId(rpcParams.Receive.SenderClientId, authId);
        }

        // HOST - receives client hive

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitHiveServerRpc(string clientHiveDataJson, PlayerResources playerResources,
            string beesJson,
            RpcParams rpcParams = default)
        {
            var clientSenderId = rpcParams.Receive.SenderClientId;

            HiveData clientHive;
            try
            {
                clientHive = JsonUtility.FromJson<HiveData>(clientHiveDataJson);
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"[HiveSessionManager] Failed to deserialize HiveData from {clientSenderId}: {e.Message}");
                return;
            }

            Debug.Log($"[HiveSessionManager.SubmitHiveServerRpc] Received hive from client {clientSenderId}.");

            var entries = HiveRegistry.GetRegistry();

            var otherHives = new List<NetworkHiveData>(); // host and other clients
            var hivesToFlatten = new List<(HiveData, Vector2Int)>();

            foreach (var entry in entries)
            {
                otherHives.Add(new NetworkHiveData
                {
                    playerId = entry.Key,
                    hiveData = entry.Value.HiveData,
                    axialOffset = entry.Value.AxialOffset,
                    playerNumTag = entry.Value.PlayerNumTag
                });

                hivesToFlatten.Add((entry.Value.HiveData, entry.Value.AxialOffset));
            }

            var allHivesFlattened = HiveMerger.FlattenHives(hivesToFlatten);

            // Find the client's offset given the flattened hives of all players (client itself excluded)
            var cellOffset = HiveMerger.FindTranslation(allHivesFlattened, clientHive);

            var wrapper = new NetworkHiveDataListWrapper
            {
                dataList = otherHives
            };
            var otherPlayersJson = JsonUtility.ToJson(wrapper);

            var freeTag = PlayerNumTag.P1;
            while (otherHives.Any(h => h.playerNumTag == freeTag)) freeTag++;

            DeliverHivesDataClientRpc(otherPlayersJson, cellOffset, freeTag, clientSenderId);

            var clientNetworkHiveData = new NetworkHiveData
            {
                hiveData = clientHive,
                playerId = clientSenderId,
                axialOffset = cellOffset,
                playerNumTag = freeTag,
                playerResources = playerResources
            };
            var clientNetworkHiveDataJson = JsonUtility.ToJson(clientNetworkHiveData);
            NotifyExistingClientsClientRpc(clientNetworkHiveDataJson, clientSenderId);

            HiveLoader.Instance.Load(clientNetworkHiveData);

            // Spawniamo le ape del client nel mondo mergiato. HiveLoader.Load
            // qui sopra ha gia' piazzato i tile/furniture del client con
            // cellOffset, quindi WorldDeltaForCellAxialOffset(cellOffset) ci
            // da la traslazione esatta che serve per le posizioni delle ape.
            // SpawnBeesFromSnapshot chiama SpawnBeeAt / SpawnQueenAtPosition
            // che fanno NetworkObject.Spawn(true) -> Netcode replica le api
            // a tutti i client (incluso quello che le ha inviate).
            Debug.Log(
                $"[HiveSessionManager.SubmitHiveServerRpc] beesJson received: {(string.IsNullOrEmpty(beesJson) ? "(empty)" : $"{beesJson.Length} chars")}. BeeManager.Instance={(BeeManager.Instance == null ? "null" : "ok")}");

            if (!string.IsNullOrEmpty(beesJson) && BeeManager.Instance != null)
            {
                try
                {
                    var beeListWrapper = JsonUtility.FromJson<BeeSnapshotListData>(beesJson);
                    var count = beeListWrapper?.snapshots?.Count ?? 0;
                    Debug.Log(
                        $"[HiveSessionManager.SubmitHiveServerRpc] Parsed {count} bee snapshot(s) from client {clientSenderId} at offset {cellOffset}.");
                    if (count > 0)
                        BeeManager.Instance.SpawnBeesFromSnapshot(beeListWrapper.snapshots, cellOffset, clientSenderId);
                }
                catch (Exception e)
                {
                    Debug.LogError(
                        $"[HiveSessionManager] Failed to deserialize bee snapshot from {clientSenderId}: {e.Message}");
                }
            }
        }

        // CLIENT - receives world offset, moves clientHiveRoot accordingly, and loads host + other clients' hives

        [Rpc(SendTo.ClientsAndHost)]
        private void DeliverHivesDataClientRpc(
            string otherPlayersJson,
            Vector2Int ownAxialOffset,
            PlayerNumTag ownPlayerNumTag,
            ulong targetClientId)
        {
            if (NetworkManager.LocalClientId != targetClientId) return;

            Debug.Log("[HiveSessionManager.DeliverHivesDataClientRpc] Received back other hives");

            if (HiveRegistry.TryGet(targetClientId, out var clientEntry))
                clientEntry.AxialOffset = ownAxialOffset;
            else
                HiveRegistry.Register(targetClientId, new HiveRegistry.HiveEntry(axialOffset: ownAxialOffset));

            var listWrapper =
                JsonUtility.FromJson<NetworkHiveDataListWrapper>(otherPlayersJson);

            foreach (var data in listWrapper.dataList)
                Debug.Log($"[HiveSessionManager] Received data: playerID {data.playerId} - offset {data.axialOffset}");

            // Load host and other clients
            HiveLoader.Instance.LoadMultiple(listWrapper.dataList);
            // Reload own hive
            HiveLoader.Instance.Load(new NetworkHiveData
            {
                hiveData = GameManager.Instance.currentGameData.hiveData,
                playerId = targetClientId,
                axialOffset = ownAxialOffset,
                playerNumTag = ownPlayerNumTag
            });

            onClientReadyToPlay?.Invoke();
        }

        // HOST - after computing offset, broadcast new client's hive to existing players

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifyExistingClientsClientRpc(string networkHiveDataJson, ulong newClientId)
        {
            if (NetworkManager.Singleton.LocalClientId == newClientId ||
                NetworkManager.Singleton.IsHost)
                return;

            NetworkHiveData networkHiveData;
            try
            {
                networkHiveData = JsonUtility.FromJson<NetworkHiveData>(networkHiveDataJson);
            }
            catch (Exception e)
            {
                Debug.LogError($"[HiveSessionManager] Failed to deserialize network data: {e.Message}");
                return;
            }

            // Existing clients load the new hive and offset its root
            HiveLoader.Instance.Load(networkHiveData);
        }

        private void OnSessionEnded()
        {
            _pendingHiveSubmit = false;
            Debug.Log("[HiveSessionManager] Session ended.");
        }
    }
}