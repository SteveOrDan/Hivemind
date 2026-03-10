using System;
using SaveAndLoad;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Network
{
    public class HiveSyncManager :NetworkBehaviour
    {
        public static HiveSyncManager Instance { get; private set; }
        
        // Fired on HOST when a client's hive data has been received and is ready to merge
        [HideInInspector] public UnityEvent<HiveData> onClientHiveReceived;

        // Fired on CLIENT when the host confirms the sync is done and the client can load
        [HideInInspector] public UnityEvent onSyncComplete;

        private string _pendingSceneName;
        
        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        // CLIENT - called by HiveJoinScreen after acceptance
        public void SendHiveToHost(HiveData hiveData, string sceneToLoad)
        {
            _pendingSceneName = sceneToLoad;

            string json = JsonUtility.ToJson(hiveData);

            if (string.IsNullOrEmpty(json))
            {
                Debug.LogError("[HiveSyncManager] Failed to serialize HiveData.");
                return;
            }

            Debug.Log("[HiveSyncManager] Sending hive data to host...");
            SubmitHiveDataServerRpc(json);
        }

        // HOST receives the client's hive data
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
                Debug.LogError($"[HiveSyncManager] Failed to deserialize HiveData from client {senderId}: {e.Message}");
                return;
            }

            Debug.Log($"[HiveSyncManager] Received hive from client {senderId}. Merging...");

            // Merge the client's hive into the host's game world.
            // This fires the event so your game logic can handle the actual merge —
            // spawning the hive, adding bees, registering facilities etc.
            onClientHiveReceived?.Invoke(clientHive);

            // Tell the client the sync is done and they can load the scene
            RpcParams targetClient = RpcTarget.Single(senderId, RpcTargetUse.Temp);
            ConfirmSyncClientRpc(targetClient);
        }

        // CLIENT receives confirmation that sync is done
        [Rpc(SendTo.SpecifiedInParams)]
        private void ConfirmSyncClientRpc(RpcParams rpcParams = default)
        {
            Debug.Log("[HiveSyncManager] Sync confirmed by host. Loading game scene...");
            onSyncComplete?.Invoke();
            NetworkManager.Singleton.SceneManager.LoadScene(_pendingSceneName, LoadSceneMode.Single);
        }
    }
}