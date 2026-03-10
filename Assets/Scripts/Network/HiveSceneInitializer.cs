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
            SceneLoader.Instance.RegisterInitializer(this);
        }

        public async void Initialize()
        {
            InitProgress = 0f;
            IsInitialized = false;
            
            // Make sure the client doesn't try to create a lobby
            if (NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsHost)
            {
                InitProgress = 1f;
                IsInitialized = true;
                return;
            }

            var hive = GameManager.Instance.currentHive;

            if (hive == null)
            {
                Debug.LogError("[HiveSceneInitializer] No hive loaded in GameManager.");
                IsInitialized = true;
                InitProgress = 1f;
                return;
            }
            
            Debug.Log("[HiveSceneInitializer] Creating lobby for hive: " + hive.name);

            await GameLobby.Instance.CreateLobby(hive.name);

            InitProgress = 1f;
            IsInitialized = true;

            Debug.Log("[HiveSceneInitializer] Lobby created, scene ready.");
        }
    }
}