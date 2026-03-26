using System;
using System.Collections.Generic;
using SaveAndLoad;
using Unity.Netcode;
using Unity.Services.Authentication;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;

namespace Network
{
    public class HiveSessionManager : NetworkBehaviour
    {
        public static HiveSessionManager Instance { get; private set; }
        
        [HideInInspector] public UnityEvent onClientReadyToPlay;
        
        private bool _pendingHiveSubmit;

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
            HiveData hiveData = GameManager.Instance.currentHive;

            if (hiveData == null)
            {
                Debug.LogError("[HiveSessionManager] No hive data in GameManager.");
                return;
            }
            
            HiveLoader.Instance.Load(new NetworkHiveData
            {
                playerId = NetworkManager.Singleton.LocalClientId,
                hiveData = hiveData,
                offsetPosition = Vector3.zero,
                axialOffset = Vector2Int.zero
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
            
            HiveData hiveData = GameManager.Instance.currentHive;

            string json = JsonUtility.ToJson(hiveData);

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[HiveSessionManager] Failed to serialize HiveData.");
                return;
            }
            
            HiveLoader.Instance.DestroyAllHives();
            HiveRegistry.Clear();

            Debug.Log("[HiveSessionManager] Sending hive to host...");
            SubmitHiveServerRpc(json);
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
        private void SubmitHiveServerRpc(string clientHiveDataJson, RpcParams rpcParams = default)
        {
            ulong clientSenderId = rpcParams.Receive.SenderClientId;

            HiveData clientHive;
            try
            {
                clientHive = JsonUtility.FromJson<HiveData>(clientHiveDataJson);
            }
            catch (Exception e)
            {
                Debug.LogError($"[HiveSessionManager] Failed to deserialize HiveData from {clientSenderId}: {e.Message}");
                return;
            }

            Debug.Log($"[HiveSessionManager.SubmitHiveServerRpc] Received hive from client {clientSenderId}.");
            
            IReadOnlyDictionary<ulong, HiveRegistry.HiveEntry> entries = HiveRegistry.GetRegistry();
            
            List<NetworkHiveData> otherHives = new List<NetworkHiveData>(); // host and other clients
            List<(HiveData, Vector2Int)> hivesToFlatten = new List<(HiveData, Vector2Int)>();
            
            foreach (var entry in entries)
            {
                otherHives.Add(new NetworkHiveData
                {
                    playerId = entry.Key,
                    hiveData = entry.Value.HiveData,
                    offsetPosition = entry.Value.PlayerHive.transform.position,
                    axialOffset = entry.Value.AxialOffset
                });
                
                hivesToFlatten.Add((entry.Value.HiveData, entry.Value.AxialOffset));
            }

            HiveData allHivesFlattened = HiveMerger.FlattenHives(hivesToFlatten);
            
            if (!HiveRegistry.TryGet(NetworkManager.Singleton.LocalClientId, out var hostEntry)
                || hostEntry.PlayerHive == null)
            {
                Debug.LogError("[HiveSessionManager] Host tilemaps not found for grid conversion.");
                return;
            }
            Tilemap referenceTilemap = hostEntry.PlayerHive.availableTilemap; //.roomsParent.GetComponentInChildren<Tilemap>();
            
            // Find the client's offset given the flattened hives of all players (client itself excluded)
            Vector2Int cellOffset = HiveMerger.FindTranslation(allHivesFlattened, clientHive);
            Vector3 worldOffset = HiveMerger.CellToWorldOffset(cellOffset, referenceTilemap);
            
            NetworkHiveDataListWrapper wrapper = new NetworkHiveDataListWrapper
            {
                dataList = otherHives
            };
            string otherPlayersJson = JsonUtility.ToJson(wrapper);
            DeliverHivesDataClientRpc(otherPlayersJson, worldOffset, cellOffset, clientSenderId);

            NetworkHiveData clientNetworkHiveData = new NetworkHiveData
            {
                hiveData = clientHive,
                offsetPosition = worldOffset,
                playerId = clientSenderId,
                axialOffset = cellOffset
            };
            string clientNetworkHiveDataJson = JsonUtility.ToJson(clientNetworkHiveData);
            NotifyExistingClientsClientRpc(clientNetworkHiveDataJson, clientSenderId);
            
            HiveLoader.Instance.Load(clientNetworkHiveData);
        }

        // CLIENT - receives world offset, moves clientHiveRoot, signals ready to play

        [Rpc(SendTo.ClientsAndHost)]
        private void DeliverHivesDataClientRpc(
            string otherPlayersJson, 
            Vector3 ownWorldOffset,
            Vector2Int ownAxialOffset,
            ulong targetClientId)
        {
            if (NetworkManager.LocalClientId != targetClientId) return;
            
            Debug.Log("[HiveSessionManager.DeliverHivesDataClientRpc] Received back other hives");
            
            if (HiveRegistry.TryGet(targetClientId, out HiveRegistry.HiveEntry clientEntry))
            {
                clientEntry.AxialOffset = ownAxialOffset;
            }
            else
            {
                HiveRegistry.Register(targetClientId, new HiveRegistry.HiveEntry(axialOffset: ownAxialOffset));
            }

            NetworkHiveDataListWrapper listWrapper =
                JsonUtility.FromJson<NetworkHiveDataListWrapper>(otherPlayersJson);

            foreach (var data in listWrapper.dataList)
            {
                Debug.Log($"[HiveSessionManager] Received data: playerID {data.playerId} - offset {data.axialOffset}");
            }

            // Load host and other clients
            HiveLoader.Instance.LoadMultiple(listWrapper.dataList);
            // Reload own hive
            HiveLoader.Instance.Load(new NetworkHiveData
            {
                hiveData = GameManager.Instance.currentHive,
                playerId = targetClientId,
                offsetPosition = ownWorldOffset,
                axialOffset = ownAxialOffset
            });

            HiveLoader.Instance.MoveOwnHiveParentTo(ownWorldOffset);

            onClientReadyToPlay?.Invoke();
        }
        
        // HOST - after computing offset, broadcast new client's hive to existing players

        [Rpc(SendTo.ClientsAndHost)]
        private void NotifyExistingClientsClientRpc(string networkHiveDataJson, ulong newClientId)
        {
            if (NetworkManager.Singleton.LocalClientId == newClientId ||
                NetworkManager.Singleton.IsHost)
            {
                return;
            }
            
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
            Debug.Log("[HiveSessionManager] Session ended.");
        }
    }
}