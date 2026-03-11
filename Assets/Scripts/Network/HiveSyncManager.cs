using System;
using SaveAndLoad;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace Network
{
    public class HiveSyncManager : NetworkBehaviour
    {
        public static HiveSyncManager Instance { get; private set; }

        // HOST - fires when a client's hive data is received and ready to merge
        [HideInInspector] public UnityEvent<HiveData> onClientHiveReceived;

        // CLIENT - fires when the host confirms the sync is complete
        [HideInInspector] public UnityEvent onSyncComplete;

        // CLIENT - progress value for the loading screen (0 to 1)
        public float SyncProgress { get; private set; }

        public void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void SendHiveToHost(HiveData hiveData)
        {
            SyncProgress = 0f;

            string json = JsonUtility.ToJson(hiveData);

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[HiveSyncManager] Failed to serialize HiveData.");
                return;
            }

            Debug.Log("[HiveSyncManager] Sending hive data to host...");
            SubmitHiveDataServerRpc(json);

            SyncProgress = 0.5f;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitHiveDataServerRpc(string hiveJson, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;

            HiveData clientHive;
            try
            {
                clientHive = JsonUtility.FromJson<HiveData>(hiveJson);
            }
            catch (Exception e)
            {
                Debug.LogError($"[HiveSyncManager] Failed to deserialize HiveData from {senderId}: {e.Message}");
                return;
            }

            Debug.Log($"[HiveSyncManager] Received hive from client {senderId}. Merging...");
            onClientHiveReceived?.Invoke(clientHive);

            ConfirmSyncClientRpc(senderId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ConfirmSyncClientRpc(ulong targetClientId)
        {
            if (NetworkManager.Singleton.LocalClientId != targetClientId) return;

            Debug.Log("[HiveSyncManager] Sync confirmed by host.");
            SyncProgress = 1f;
            onSyncComplete?.Invoke();
        }
    }
}