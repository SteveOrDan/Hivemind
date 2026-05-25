using System.Collections.Generic;
using System.Threading.Tasks;
using Bee.Species;
using Input;
using Network;
using SaveAndLoad;
using UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System;
using Random = UnityEngine.Random;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TrailerBeeSwarmTransition : MonoBehaviour
    {
        private const int TrailerPresentationLayer = 2;

        public static bool StartAsOverlay { get; set; }
        public static event Action FullCoverageReached;
        public static event Action TransitionCompleted;

        private enum SwarmPhase
        {
            Waiting,
            Swarming,
            FullCoverageHold,
            Revealing,
            CameraHandoff,
            Complete
        }

        private static TrailerBeeSwarmTransition _instance;

        [Header("Scene Transition")]
        [SerializeField] private string bootstrapSceneName = "MainMenu";
        [SerializeField] private string nextSceneName = "TestGame";
        [SerializeField] private bool loadNextScene = false;
        [SerializeField] private float swarmStartDelay = 18f;

        [Header("Bee Assets")]
        [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;
        [SerializeField] private Camera targetCamera;

        [Header("Transition Camera")]
        [SerializeField] private float introOrthographicSize = 8.5f;
        [SerializeField] private float gameplayRevealZoomMultiplier = 1.45f;
        [SerializeField] private float farViewFollowLerp = 5f;
        [SerializeField] private float cameraHandoffDuration = 1.1f;
        [SerializeField, Range(0f, 1f)] private float handoffFadePeakAlpha = 0.22f;
        [SerializeField] private float trailerBeeVisualScaleMultiplier = 1.35f;

        [Header("Spawn Tuning")]
        [SerializeField] private float initialSpawnRate = 3f;
        [SerializeField] private float peakSpawnRate = 72f;
        [SerializeField] private float growthDuration = 6f;
        [SerializeField] private float peakPlateauDuration = 1.5f;
        [SerializeField] private float minScale = 0.82f;
        [SerializeField] private float maxScale = 1.12f;
        [SerializeField] private float minSpeed = 3.75f;
        [SerializeField] private float maxSpeed = 6.25f;
        [SerializeField] private float horizontalSpawnMargin = 1.5f;
        [SerializeField] private float verticalSpawnMargin = 0.85f;
        [SerializeField, Range(0f, 1f)] private float monoSpeciesChance = 0.4f;
        [SerializeField, Range(0f, 1f)] private float honeyBeeDominanceChance = 0.8f;
        [SerializeField, Range(0f, 1f)] private float giantBeeChance = 0.18f;
        [SerializeField] private float giantMinScaleMultiplier = 1.35f;
        [SerializeField] private float giantMaxScaleMultiplier = 1.75f;
        [SerializeField] private float giantSpeedMultiplier = 0.82f;

        [Header("Coverage")]
        [SerializeField] private int targetActiveBees = 180;
        [SerializeField] private float targetCoverageRatio = 1.45f;
        [SerializeField] private float fullCoverageHoldDuration = 1.8f;
        [SerializeField] private int coverageBandCount = 16;
        [SerializeField] private int minBeesPerBand = 4;
        [SerializeField] private int extraFillPerSparseBand = 2;

        private readonly List<BeeSpeciesDefinitionScrObj> _availableSpecies = new();
        private readonly List<BeeSpeciesDefinitionScrObj> _nonHoneySpecies = new();
        private readonly List<TrailerSwarmBee> _activeBees = new();
        private BeeSpeciesDefinitionScrObj _honeyBeeDefinition;
        private GameObject _trailerLogoObject;
        private Camera _transitionCamera;
        private Camera _gameplayCamera;
        private Image _handoffFadeImage;
        private GameObject _handoffFadeCanvasObject;
        private Vector3 _handoffStartPosition;
        private float _handoffStartSize;

        private SwarmPhase _phase = SwarmPhase.Waiting;
        private float _phaseElapsed;
        private float _spawnAccumulator;
        private float _referenceOrthographicSize = 5f;
        private bool _hasLoadedNextScene;
        private bool _bootstrapStarted;
        private bool _gameplayReady;
        private bool _bootstrapSceneLoaded;
        private bool _isOverlayMode;
        private bool _hasRaisedFullCoverageEvent;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            _isOverlayMode = StartAsOverlay;
            StartAsOverlay = false;

            if (targetCamera == null)
                targetCamera = Camera.main;

            SetupTransitionCamera();
            SetupTrailerPresentationLayer();
            PrepareTrailerLogo();

            BuildSpeciesPool();
        }

        private void Update()
        {
            if (_phase == SwarmPhase.Complete)
                return;

            if (targetCamera == null)
                targetCamera = _transitionCamera != null ? _transitionCamera : Camera.main;

            float deltaTime = Time.unscaledDeltaTime;
            _phaseElapsed += deltaTime;

            if (_phase == SwarmPhase.Waiting)
            {
                if (_phaseElapsed >= swarmStartDelay)
                {
                    _phase = SwarmPhase.Swarming;
                    _phaseElapsed = 0f;
                    _spawnAccumulator = 0f;
                }

                return;
            }

            if (_phase == SwarmPhase.Swarming)
            {
                SpawnBees(deltaTime);

                if (HasReachedScreenCoverage())
                {
                    _phase = SwarmPhase.FullCoverageHold;
                    _phaseElapsed = 0f;
                    HandleFullCoverageReached();
                }

                return;
            }

            if (_phase == SwarmPhase.FullCoverageHold)
            {
                if (!_isOverlayMode && !_bootstrapStarted)
                {
                    _bootstrapStarted = true;
                    _ = BootstrapGameplayUnderSwarm();
                }

                SpawnBees(deltaTime);
                MaintainFarRevealView(deltaTime);

                bool canReveal = _isOverlayMode || _gameplayReady;
                if (_phaseElapsed >= fullCoverageHoldDuration && canReveal)
                {
                    _phase = SwarmPhase.Revealing;
                    _phaseElapsed = 0f;
                    if (!_isOverlayMode)
                        LoadNextScene();
                }

                return;
            }

            if (_phase == SwarmPhase.Revealing)
            {
                bool revealCompleted = _activeBees.Count == 0 && (_isOverlayMode || _gameplayReady);
                if (revealCompleted)
                {
                    if (_isOverlayMode)
                        CompleteTransition();
                    else
                        BeginCameraHandoff();
                }

                return;
            }

            if (_phase == SwarmPhase.CameraHandoff)
            {
                UpdateCameraHandoff(deltaTime);
            }
        }

        public void NotifyBeeDespawned(TrailerSwarmBee bee)
        {
            _activeBees.Remove(bee);
        }

        public float GetVisualScaleMultiplier()
        {
            Camera activeCamera = _transitionCamera != null ? _transitionCamera : targetCamera;
            if (activeCamera == null || !activeCamera.orthographic)
                return 1f;

            float cameraCompensation = Mathf.Max(0.25f, activeCamera.orthographicSize / Mathf.Max(0.01f, _referenceOrthographicSize));
            return cameraCompensation * Mathf.Max(0.01f, trailerBeeVisualScaleMultiplier);
        }

        public Camera GetTransitionCamera()
        {
            return _transitionCamera != null ? _transitionCamera : targetCamera;
        }

        private void BuildSpeciesPool()
        {
            _availableSpecies.Clear();
            _nonHoneySpecies.Clear();
            _honeyBeeDefinition = null;

            if (speciesRegistry == null)
                return;

            speciesRegistry.Init();

            foreach (BeeSpeciesDefinitionScrObj definition in speciesRegistry.speciesDefinitions)
            {
                if (definition == null)
                    continue;

                if (definition.headSprite == null || definition.bodySprite == null || definition.stingerSprite == null)
                    continue;

                _availableSpecies.Add(definition);

                if (definition.species == Bee.BeeSpecies.HoneyBee)
                    _honeyBeeDefinition = definition;
                else
                    _nonHoneySpecies.Add(definition);
            }
        }

        private void SpawnBees(float deltaTime)
        {
            if (_availableSpecies.Count == 0 || targetCamera == null)
                return;

            float rate = GetCurrentSpawnRate();
            _spawnAccumulator += rate * deltaTime;

            while (_spawnAccumulator >= 1f)
            {
                _spawnAccumulator -= 1f;
                SpawnSingleBee();
            }

            FillSparseVerticalBands();
        }

        private float GetCurrentSpawnRate()
        {
            float rampDuration = Mathf.Max(0.001f, growthDuration - Mathf.Max(0f, peakPlateauDuration));
            float progress = Mathf.Clamp01(_phaseElapsed / rampDuration);
            float ratio = peakSpawnRate / Mathf.Max(initialSpawnRate, 0.001f);
            return initialSpawnRate * Mathf.Pow(ratio, progress);
        }

        private void SpawnSingleBee()
        {
            SpawnSingleBee(null);
        }

        private void SpawnSingleBee(float? forcedY)
        {
            Vector3 spawnPosition = GetSpawnPosition(forcedY);
            float scale = Random.Range(minScale, maxScale);
            float speedJitter = Random.Range(0.92f, 1.08f);
            bool isGiantBee = Random.value < giantBeeChance;

            if (isGiantBee)
                scale *= Random.Range(giantMinScaleMultiplier, giantMaxScaleMultiplier);

            float scaleT = Mathf.InverseLerp(minScale, maxScale * giantMaxScaleMultiplier, scale);
            float speed = Mathf.Lerp(maxSpeed, minSpeed, scaleT) * speedJitter;
            if (isGiantBee)
                speed *= giantSpeedMultiplier;

            int sortingOrder = Mathf.RoundToInt((10f - spawnPosition.y) * 10f);
            if (isGiantBee)
                sortingOrder -= 30;

            BeeSpeciesDefinitionScrObj head;
            BeeSpeciesDefinitionScrObj body;
            BeeSpeciesDefinitionScrObj stinger;

            if (_honeyBeeDefinition != null && Random.value < honeyBeeDominanceChance)
            {
                head = _honeyBeeDefinition;
                body = _honeyBeeDefinition;
                stinger = _honeyBeeDefinition;
            }
            else if (Random.value < monoSpeciesChance)
            {
                BeeSpeciesDefinitionScrObj monoSpecies = GetRandomNonHoneyDefinition();
                head = monoSpecies;
                body = monoSpecies;
                stinger = monoSpecies;
            }
            else
            {
                head = GetRandomNonHoneyDefinition();
                body = GetRandomNonHoneyDefinition();
                stinger = GetRandomNonHoneyDefinition();
            }

            GameObject beeObject = new GameObject("TrailerSwarmBee");
            beeObject.transform.SetParent(transform, false);
            TrailerSwarmBee swarmBee = beeObject.AddComponent<TrailerSwarmBee>();
            swarmBee.Initialize(this, head, body, stinger, spawnPosition, scale, speed, sortingOrder);
            _activeBees.Add(swarmBee);
        }

        private Vector3 GetSpawnPosition(float? forcedY = null)
        {
            float halfHeight = targetCamera.orthographicSize;
            float halfWidth = halfHeight * targetCamera.aspect;
            Vector3 cameraPosition = targetCamera.transform.position;
            float y = forcedY ?? Random.Range(
                cameraPosition.y - halfHeight - verticalSpawnMargin,
                cameraPosition.y + halfHeight + verticalSpawnMargin);

            return new Vector3(
                cameraPosition.x + halfWidth + horizontalSpawnMargin + Random.Range(0f, 2f),
                y,
                0f);
        }

        private void FillSparseVerticalBands()
        {
            if (targetCamera == null || coverageBandCount <= 0 || minBeesPerBand <= 0)
                return;

            float halfHeight = targetCamera.orthographicSize;
            float cameraY = targetCamera.transform.position.y;
            float minY = cameraY - halfHeight;
            float bandHeight = (halfHeight * 2f) / coverageBandCount;
            if (bandHeight <= 0.001f)
                return;

            int[] counts = new int[coverageBandCount];

            for (int i = 0; i < _activeBees.Count; i++)
            {
                TrailerSwarmBee bee = _activeBees[i];
                if (bee == null)
                    continue;

                float y = bee.transform.position.y;
                int bandIndex = Mathf.FloorToInt((y - minY) / bandHeight);
                if (bandIndex >= 0 && bandIndex < coverageBandCount)
                    counts[bandIndex]++;
            }

            for (int bandIndex = 0; bandIndex < coverageBandCount; bandIndex++)
            {
                int deficit = minBeesPerBand - counts[bandIndex];
                if (deficit <= 0)
                    continue;

                float bandStartY = minY + (bandIndex * bandHeight);
                float bandEndY = bandStartY + bandHeight;

                deficit += extraFillPerSparseBand;

                for (int i = 0; i < deficit; i++)
                    SpawnSingleBee(Random.Range(bandStartY, bandEndY));
            }
        }

        private BeeSpeciesDefinitionScrObj GetRandomDefinition()
        {
            return _availableSpecies[Random.Range(0, _availableSpecies.Count)];
        }

        private BeeSpeciesDefinitionScrObj GetRandomNonHoneyDefinition()
        {
            if (_nonHoneySpecies.Count > 0)
                return _nonHoneySpecies[Random.Range(0, _nonHoneySpecies.Count)];

            return GetRandomDefinition();
        }

        private bool HasReachedScreenCoverage()
        {
            if (targetCamera == null)
                return false;

            if (_activeBees.Count >= targetActiveBees)
                return true;

            float totalArea = 0f;
            for (int i = 0; i < _activeBees.Count; i++)
            {
                if (_activeBees[i] != null)
                    totalArea += _activeBees[i].ApproximateArea * 0.6f;
            }

            float halfHeight = targetCamera.orthographicSize;
            float halfWidth = halfHeight * targetCamera.aspect;
            float screenArea = (halfWidth * 2f) * (halfHeight * 2f);

            if (screenArea <= 0.01f)
                return false;

            float coverageRatio = totalArea / screenArea;
            return coverageRatio >= targetCoverageRatio;
        }

        private void LoadNextScene()
        {
            if (_hasLoadedNextScene || !loadNextScene || string.IsNullOrWhiteSpace(nextSceneName))
                return;

            _hasLoadedNextScene = true;
            SceneManager.LoadScene(nextSceneName, LoadSceneMode.Single);
        }

        private async Task BootstrapGameplayUnderSwarm()
        {
            await EnsureBootstrapSceneLoaded();

            await WaitForCoreSystems();

            if (SaveAndLoadSystem.Service == null || GameManager.Instance == null)
                return;

            HiveSummary summary = SaveAndLoadSystem.Service.CreateHive(GenerateSequentialHiveName());
            GameData gameData = SaveAndLoadSystem.Service.LoadGameData(summary.id);
            if (gameData == null)
                return;

            await GameManager.Instance.StartHostSession(gameData);

            if (InputManager.Instance != null)
                InputManager.Instance.SwitchContext(InputContext.Game);

            await WaitForGameplayReady();
            _gameplayCamera = FindGameplayCamera();
            SnapTransitionCameraToFarRevealView();
            _gameplayReady = true;
        }

        private async Task EnsureBootstrapSceneLoaded()
        {
            if (_bootstrapSceneLoaded || string.IsNullOrWhiteSpace(bootstrapSceneName))
                return;

            Scene bootstrapScene = SceneManager.GetSceneByName(bootstrapSceneName);
            if (!bootstrapScene.IsValid() || !bootstrapScene.isLoaded)
            {
                AsyncOperation loadOperation = SceneManager.LoadSceneAsync(bootstrapSceneName, LoadSceneMode.Additive);
                if (loadOperation != null)
                {
                    while (!loadOperation.isDone)
                        await Task.Yield();
                }
            }

            _bootstrapSceneLoaded = true;
        }

        private async Task WaitForCoreSystems()
        {
            while (GameManager.Instance == null ||
                   SaveAndLoadSystem.Service == null ||
                   GameLobby.Instance == null ||
                   HiveLoader.Instance == null)
            {
                await Task.Yield();
            }
        }

        private async Task WaitForGameplayReady()
        {
            while (GameManager.Instance == null ||
                   GameManager.Instance.gameRoot == null ||
                   !GameManager.Instance.gameRoot.activeInHierarchy ||
                   HiveLoader.Instance == null ||
                   !HiveLoader.Instance.IsInitialized)
            {
                await Task.Yield();
            }
        }

        private void SetupTransitionCamera()
        {
            _transitionCamera = targetCamera;
            if (_transitionCamera == null)
                return;

            if (!_isOverlayMode)
                DontDestroyOnLoad(_transitionCamera.gameObject);
            _transitionCamera.depth = 200f;
            _transitionCamera.tag = "Untagged";

            AudioListener listener = _transitionCamera.GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = false;

            if (_transitionCamera.orthographic)
                _transitionCamera.orthographicSize = Mathf.Max(0.01f, introOrthographicSize);

            if (_transitionCamera.orthographic)
                _referenceOrthographicSize = Mathf.Max(0.01f, _transitionCamera.orthographicSize);

            _transitionCamera.clearFlags = CameraClearFlags.SolidColor;
            _transitionCamera.backgroundColor = Color.black;
            _transitionCamera.cullingMask = 1 << TrailerPresentationLayer;
            targetCamera = _transitionCamera;
            EnsureFadeOverlay();

            if (_isOverlayMode)
                AlignTransitionCameraToGameplayCamera();
        }

        private void SetupTrailerPresentationLayer()
        {
            Scene ownerScene = gameObject.scene;
            if (!ownerScene.IsValid())
                return;

            GameObject[] rootObjects = ownerScene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                GameObject rootObject = rootObjects[i];
                if (_transitionCamera != null && rootObject == _transitionCamera.gameObject)
                    continue;

                SetLayerRecursively(rootObject, TrailerPresentationLayer);
            }
        }

        private void PrepareTrailerLogo()
        {
            _trailerLogoObject = GameObject.Find("TrailerLogo");
            if (_trailerLogoObject == null)
                return;

            SpriteRenderer logoRenderer = _trailerLogoObject.GetComponent<SpriteRenderer>();
            if (logoRenderer != null)
            {
                logoRenderer.sortingOrder = 1000;
                _trailerLogoObject.transform.position = new Vector3(
                    _transitionCamera != null ? _transitionCamera.transform.position.x : 0f,
                    _transitionCamera != null ? _transitionCamera.transform.position.y : 0f,
                    0f);
            }

            Animator animator = _trailerLogoObject.GetComponent<Animator>();
            if (animator != null)
                animator.enabled = false;

            TrailerLogoIntroMotion introMotion = _trailerLogoObject.GetComponent<TrailerLogoIntroMotion>();
            if (introMotion != null)
            {
                introMotion.enabled = true;
                introMotion.ConfigureForRuntime(_transitionCamera, logoRenderer);
            }
        }

        private void HandleFullCoverageReached()
        {
            if (_hasRaisedFullCoverageEvent)
                return;

            _hasRaisedFullCoverageEvent = true;

            if (_isOverlayMode && _transitionCamera != null)
            {
                _gameplayCamera = FindGameplayCamera();
                SnapTransitionCameraToFarRevealView();
                _transitionCamera.clearFlags = CameraClearFlags.Depth;
                _transitionCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _transitionCamera.cullingMask = ~0;
            }

            if (_trailerLogoObject != null)
                _trailerLogoObject.SetActive(false);

            FullCoverageReached?.Invoke();
        }

        private void EnsureFadeOverlay()
        {
            if (_handoffFadeImage != null)
                return;

            GameObject canvasObject = new("TrailerTransitionFadeCanvas");
            DontDestroyOnLoad(canvasObject);
            _handoffFadeCanvasObject = canvasObject;

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            GameObject imageObject = new("Fade");
            imageObject.transform.SetParent(canvasObject.transform, false);

            RectTransform rectTransform = imageObject.AddComponent<RectTransform>();
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;

            _handoffFadeImage = imageObject.AddComponent<Image>();
            _handoffFadeImage.color = new Color(0f, 0f, 0f, 0f);
            _handoffFadeImage.raycastTarget = false;
        }

        private Camera FindGameplayCamera()
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera == null || camera == _transitionCamera || !camera.isActiveAndEnabled)
                    continue;

                if (camera.CompareTag("MainCamera"))
                    return camera;
            }

            return Camera.main != _transitionCamera ? Camera.main : null;
        }

        private void MaintainFarRevealView(float deltaTime)
        {
            if (_transitionCamera == null)
                return;

            _gameplayCamera = FindGameplayCamera();
            if (_gameplayCamera == null || !_gameplayCamera.orthographic)
                return;

            Vector3 desiredPosition = GetFarRevealPosition();
            float desiredSize = GetFarRevealSize();
            float lerpT = 1f - Mathf.Exp(-farViewFollowLerp * deltaTime);

            _transitionCamera.transform.position = Vector3.Lerp(
                _transitionCamera.transform.position,
                desiredPosition,
                lerpT);
            _transitionCamera.orthographicSize = Mathf.Lerp(
                _transitionCamera.orthographicSize,
                desiredSize,
                lerpT);
        }

        private void SnapTransitionCameraToFarRevealView()
        {
            if (_transitionCamera == null)
                return;

            _gameplayCamera = FindGameplayCamera();
            if (_gameplayCamera == null || !_gameplayCamera.orthographic)
                return;

            _transitionCamera.transform.position = GetFarRevealPosition();
            _transitionCamera.orthographicSize = GetFarRevealSize();
        }

        private void AlignTransitionCameraToGameplayCamera()
        {
            if (_transitionCamera == null)
                return;

            _gameplayCamera = FindGameplayCamera();
            if (_gameplayCamera == null)
                return;

            Vector3 gameplayPosition = _gameplayCamera.transform.position;
            _transitionCamera.transform.position = new Vector3(
                gameplayPosition.x,
                gameplayPosition.y,
                _transitionCamera.transform.position.z);
        }

        private Vector3 GetFarRevealPosition()
        {
            Vector3 gameplayPosition = _gameplayCamera.transform.position;
            return new Vector3(gameplayPosition.x, gameplayPosition.y, _transitionCamera.transform.position.z);
        }

        private float GetFarRevealSize()
        {
            return _gameplayCamera.orthographicSize * gameplayRevealZoomMultiplier;
        }

        private void BeginCameraHandoff()
        {
            _phase = SwarmPhase.CameraHandoff;
            _phaseElapsed = 0f;
            _handoffStartPosition = _transitionCamera != null ? _transitionCamera.transform.position : Vector3.zero;
            _handoffStartSize = _transitionCamera != null ? _transitionCamera.orthographicSize : 0f;
        }

        private void UpdateCameraHandoff(float deltaTime)
        {
            if (_transitionCamera == null)
            {
                CompleteTransition();
                return;
            }

            _gameplayCamera = FindGameplayCamera();
            if (_gameplayCamera == null || !_gameplayCamera.orthographic)
                return;

            float t = Mathf.Clamp01(_phaseElapsed / Mathf.Max(0.001f, cameraHandoffDuration));
            float eased = EaseInOutCubic(t);

            Vector3 targetPosition = new Vector3(
                _gameplayCamera.transform.position.x,
                _gameplayCamera.transform.position.y,
                _transitionCamera.transform.position.z);

            _transitionCamera.transform.position = Vector3.Lerp(_handoffStartPosition, targetPosition, eased);
            _transitionCamera.orthographicSize = Mathf.Lerp(_handoffStartSize, _gameplayCamera.orthographicSize, eased);

            if (_handoffFadeImage != null)
            {
                float alpha = Mathf.Sin(t * Mathf.PI) * handoffFadePeakAlpha;
                _handoffFadeImage.color = new Color(0f, 0f, 0f, alpha);
            }

            if (t >= 1f)
                CompleteTransition();
        }

        private void CompleteTransition()
        {
            if (_handoffFadeImage != null)
                _handoffFadeImage.color = new Color(0f, 0f, 0f, 0f);

            if (_transitionCamera != null)
                Destroy(_transitionCamera.gameObject);

            if (_handoffFadeCanvasObject != null)
                Destroy(_handoffFadeCanvasObject);

            TransitionCompleted?.Invoke();
            _phase = SwarmPhase.Complete;
            Destroy(gameObject);
        }

        private static float EaseInOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f
                ? 4f * t * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }

        private static void SetLayerRecursively(GameObject rootObject, int layer)
        {
            rootObject.layer = layer;

            Transform transform = rootObject.transform;
            for (int i = 0; i < transform.childCount; i++)
                SetLayerRecursively(transform.GetChild(i).gameObject, layer);
        }

        private string GenerateSequentialHiveName()
        {
            int maxIndex = 0;
            if (SaveAndLoadSystem.Service != null)
            {
                List<HiveSummary> summaries = SaveAndLoadSystem.Service.GetAllSummaries();
                for (int i = 0; i < summaries.Count; i++)
                {
                    HiveSummary summary = summaries[i];
                    if (summary == null || string.IsNullOrWhiteSpace(summary.name))
                        continue;

                    const string Prefix = "Trailer Hive ";
                    if (!summary.name.StartsWith(Prefix))
                        continue;

                    string suffix = summary.name.Substring(Prefix.Length);
                    if (int.TryParse(suffix, out int parsedIndex) && parsedIndex > maxIndex)
                        maxIndex = parsedIndex;
                }
            }

            return $"Trailer Hive {(maxIndex + 1).ToString("000")}";
        }
    }
}
