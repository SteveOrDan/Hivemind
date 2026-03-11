using System.Threading.Tasks;
using UI.LoadingScreen;
using Unity.Netcode;
using UnityEngine;

namespace Network
{
    public class HiveSceneInitializer : MonoBehaviour, ISceneInitializer
    {
        public float InitProgress { get; private set; }
        public bool IsInitialized { get; private set; }

        private void Awake()
        {
            bool isClient = NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsHost;

            if (!isClient)
                SceneLoader.Instance.RegisterInitializer(this);
        }

        public async void Initialize()
        {
            InitProgress = 0f;
            IsInitialized = false;

            bool isClient = NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsHost;

            if (isClient)
                await InitializeAsClient();
            else
                await InitializeAsHost();
        }

        // HOST: create lobby in the background while the loading screen is visible
        private async Task InitializeAsHost()
        {
            var hive = GameManager.Instance.currentHive;

            if (hive == null)
            {
                Debug.LogError("[HiveSceneInitializer] No hive loaded in GameManager.");
                Complete();
                return;
            }

            string lobbyName = string.IsNullOrWhiteSpace(hive.name) ? "Unnamed Hive" : hive.name;
            await GameLobby.Instance.CreateLobby(lobbyName);

            Complete();
            Debug.Log("[HiveSceneInitializer] Host init done, lobby created.");
        }

        // CLIENT: send hive data to host and wait for sync confirmation
        private async Task InitializeAsClient()
        {
            var hive = GameManager.Instance.currentHive;

            if (hive == null)
            {
                Debug.LogError("[HiveSceneInitializer] No hive loaded in GameManager.");
                Complete();
                return;
            }

            bool syncDone = false;

            HiveSyncManager.Instance.onSyncComplete.AddListener(() => syncDone = true);
            HiveSyncManager.Instance.SendHiveToHost(hive);

            // Wait until the host confirms the sync is complete
            while (!syncDone)
            {
                InitProgress = HiveSyncManager.Instance.SyncProgress;
                await Task.Yield();
            }

            HiveSyncManager.Instance.onSyncComplete.RemoveAllListeners();

            Complete();
            Debug.Log("[HiveSceneInitializer] Client init done, hive synced.");
        }

        private void Complete()
        {
            InitProgress = 1f;
            IsInitialized = true;
        }
    }
}