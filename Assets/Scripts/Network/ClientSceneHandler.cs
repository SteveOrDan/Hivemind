using System.Collections;
using UI.LoadingScreen;
using Unity.Netcode;
using UnityEngine;

namespace Network
{
    public class ClientSceneHandler : MonoBehaviour
    {
        public static ClientSceneHandler Instance { get; private set; }
        
        [SerializeField] private LoadingScreen loadingScreen;

        private HiveSceneInitializer _currentInitializer;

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

        public void RegisterSceneEvents()
        {
            NetworkManager.Singleton.SceneManager.OnSceneEvent -= OnSceneEvent;
            NetworkManager.Singleton.SceneManager.OnSceneEvent += OnSceneEvent;
            Debug.Log("[ClientSceneHandler] Scene events registered.");
        }

        private void OnSceneEvent(SceneEvent sceneEvent)
        {
            // Only handle events on the client side - host uses SceneLoader
            if (NetworkManager.Singleton.IsHost) return;

            switch (sceneEvent.SceneEventType)
            {
                case SceneEventType.Load:
                    OnSceneLoadStarted();
                    break;

                case SceneEventType.LoadComplete:
                    OnSceneLoadComplete();
                    break;
            }
        }

        private void OnSceneLoadStarted()
        {
            _currentInitializer = null;

            LoadingScreen.Instance.UpdateCallbacks(
                getProgress: () => _currentInitializer != null ? _currentInitializer.InitProgress : 0f,
                isDone: () => _currentInitializer != null && _currentInitializer.IsInitialized
            );
        }

        private void OnSceneLoadComplete()
        {
            // Give one frame for Awake() calls in the new scene to run,
            // then let HiveSceneInitializer register itself and call Initialize()
            StartCoroutine(InitializeAfterFrame());
        }

        private IEnumerator InitializeAfterFrame()
        {
            yield return null;

            // Find the initializer that just registered itself in the new scene
            _currentInitializer = FindFirstObjectByType<HiveSceneInitializer>();

            if (_currentInitializer == null)
            {
                Debug.LogWarning("[ClientSceneHandler] No HiveSceneInitializer found in scene, hiding loading screen.");
                loadingScreen.Hide();
                yield break;
            }

            _currentInitializer.Initialize();

            Debug.Log("[ClientSceneHandler] HiveSceneInitializer found, initialization started.");
        }
    }
}