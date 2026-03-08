using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UI.LoadingScreen
{
    public class SceneLoader : MonoBehaviour
    {
        public static SceneLoader Instance { get; private set; }

        [SerializeField] private LoadingScreen loadingScreen;
        
        private readonly List<ISceneInitializer> _initializers = new ();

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
        
        public void RegisterInitializer(ISceneInitializer initializer)
        {
            _initializers.Add(initializer);
        }

        public void LoadScene(string sceneName)
        {
            StartCoroutine(LoadSceneAsync(sceneName));
        }

        private IEnumerator LoadSceneAsync(string sceneName)
        {
            _initializers.Clear();

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);

            if (operation == null)
            {
                Debug.LogError($"[SceneLoader] {sceneName} couldn't be found.");
                yield break;
            }
            
            operation.allowSceneActivation = false;
            
            loadingScreen.Show(
                getProgress: () =>
                {
                    if (_initializers.Count == 0) return 1f;
                    float total = 0f;
                    
                    foreach (var init in _initializers)
                    {
                        total += init.InitProgress;
                    }
                    
                    return total / _initializers.Count;
                },
                isDone: () =>
                {
                    if (_initializers.Count == 0) return true;
                    
                    foreach (var init in _initializers)
                    {
                        if (!init.IsInitialized) return false;
                    }
                    
                    return true;
                }
            );
            
            yield return new WaitUntil(() => loadingScreen.IsFadedIn);

            while (operation.progress < 0.9f)
                yield return null;

            operation.allowSceneActivation = true;

            // Give one frame for all Awake() calls to register their initializers
            yield return null;

            foreach (var init in _initializers)
            {
                init.Initialize();
            }
            
            yield return new WaitUntil(() => !loadingScreen.IsShowing);
        }
    }
}