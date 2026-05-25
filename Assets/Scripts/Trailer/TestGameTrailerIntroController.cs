using System.Collections;
using System.Collections.Generic;
using Input;
using Bee.Species;
using UI;
using UI.Loading;
using UnityEngine;
using UnityEngine.Serialization;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TestGameTrailerIntroController : MonoBehaviour
    {
        private const float DefaultIntroDuration = 20.05f;

        [Header("Intro Toggle")]
        [FormerlySerializedAs("playIntroOnSessionStart")]
        [SerializeField] private bool enableIntro = true;

        [SerializeField] private bool playOnlyOncePerSession = true;
        [SerializeField] private Sprite logoSprite;
        [SerializeField] private RuntimeAnimatorController logoAnimatorController;
        [SerializeField] private float introDuration = DefaultIntroDuration;
        [SerializeField] private float overlayPadding = 1f;
        [SerializeField] private int overlaySortingOrder = 900;
        [SerializeField] private int logoSortingOrder = 1000;
        [SerializeField] private float logoScale = 3f;
        [SerializeField] private float blackOverlayHoldAfterPeak = 2f;
        [SerializeField] private float blackOverlayFadeDuration = 1.25f;
        [SerializeField] private BeeSpeciesRegistryScrObj swarmSpeciesRegistry;
        [SerializeField] private string flapResourcesFolder = "TrailerLogoWithBeesAligned";
        [SerializeField] private string flapFramePrefix = "Frame";
        [SerializeField] private int flapFrameCount = 5;
        [SerializeField] private float flapFramesPerSecond = 11f;

        private static bool _hasPlayedThisSession;
        private static Sprite _overlaySprite;

        private bool _introRunning;
        private bool _gameplayRevealStarted;
        private GameObject _gameCanvasRoot;
        private GameObject _introRoot;
        private GameObject _blackOverlayObject;
        private SpriteRenderer _blackOverlayRenderer;
        private TestGameTrailerSwarmOverlay _swarmOverlay;
        private readonly List<SpriteRenderer> _hiddenBeeRenderers = new();

        private void Awake()
        {
            _gameCanvasRoot = FindGameCanvasRoot();
        }

        private void Start()
        {
            if (!enableIntro)
                return;

            if (playOnlyOncePerSession && _hasPlayedThisSession)
                return;

            StartCoroutine(PlayIntroWhenGameplayIsReady());
        }

        private IEnumerator PlayIntroWhenGameplayIsReady()
        {
            while (_introRunning)
                yield return null;

            while (GameManager.Instance == null ||
                   GameManager.Instance.gameRoot == null ||
                   !GameManager.Instance.gameRoot.activeInHierarchy ||
                   HiveLoader.Instance == null ||
                   !HiveLoader.Instance.IsInitialized ||
                   TimeManager.Instance == null)
            {
                yield return null;
            }

            while (LoadingScreen.Instance != null && LoadingScreen.Instance.IsShowing)
                yield return null;

            yield return null;

            Camera gameplayCamera = FindGameplayCamera();
            if (gameplayCamera == null || logoSprite == null || logoAnimatorController == null)
                yield break;

            _introRunning = true;
            _hasPlayedThisSession = true;
            _gameplayRevealStarted = false;

            TimeManager.Instance.SetPaused(true);
            SetGameUiVisible(false);
            HideGameplayBees();
            SpawnIntroOverlay(gameplayCamera);

            yield return new WaitForSecondsRealtime(Mathf.Max(0.01f, introDuration));

            while (_swarmOverlay != null && !_swarmOverlay.IsFinished)
            {
                if (!_gameplayRevealStarted && _swarmOverlay.IsInFinalHalfSecond)
                    RestoreGameplayBees();

                yield return null;
            }

            if (_introRoot != null)
                Destroy(_introRoot);

            _blackOverlayObject = null;
            _swarmOverlay = null;
            RestoreGameplayBees();
            if (TimeManager.Instance != null)
                TimeManager.Instance.SetPaused(false);
            SetGameUiVisible(true);

            if (InputManager.Instance != null)
                InputManager.Instance.SwitchContext(InputContext.Game);

            _introRunning = false;
        }

        private void SpawnIntroOverlay(Camera gameplayCamera)
        {
            if (_introRoot != null)
                Destroy(_introRoot);

            Vector3 cameraPosition = gameplayCamera.transform.position;
            _introRoot = new GameObject("TestGameIntroOverlay");
            _introRoot.transform.position = new Vector3(cameraPosition.x, cameraPosition.y, 0f);

            CreateBlackOverlay(_introRoot.transform, gameplayCamera);
            CreateAnimatedLogo(_introRoot.transform);
            CreateSwarmOverlay(_introRoot.transform, gameplayCamera);
        }

        private void CreateBlackOverlay(Transform parent, Camera gameplayCamera)
        {
            GameObject overlayObject = new("BlackOverlay");
            overlayObject.transform.SetParent(parent, false);
            overlayObject.transform.localPosition = new Vector3(0f, 0f, 0f);
            overlayObject.transform.localScale = Vector3.one;
            _blackOverlayObject = overlayObject;

            SpriteRenderer renderer = overlayObject.AddComponent<SpriteRenderer>();
            renderer.sprite = GetOverlaySprite();
            renderer.color = Color.black;
            renderer.sortingOrder = overlaySortingOrder;
            _blackOverlayRenderer = renderer;

            float worldHeight = gameplayCamera.orthographicSize * 2f;
            float worldWidth = worldHeight * gameplayCamera.aspect;
            overlayObject.transform.localScale = new Vector3(worldWidth + overlayPadding, worldHeight + overlayPadding, 1f);
        }

        private void CreateAnimatedLogo(Transform parent)
        {
            GameObject logoObject = new("IntroLogo");
            logoObject.transform.SetParent(parent, false);
            logoObject.transform.localPosition = Vector3.zero;
            logoObject.transform.localScale = Vector3.one;

            SpriteRenderer renderer = logoObject.AddComponent<SpriteRenderer>();
            renderer.sprite = logoSprite;
            renderer.sortingOrder = logoSortingOrder;

            logoObject.transform.localScale = new Vector3(logoScale, logoScale, 1f);

            Animator animator = logoObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = logoAnimatorController;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.Play("LogoGIU", 0, 0f);
            animator.Update(0f);

            TrailerLogoBeeFlapAnimator flapAnimator = logoObject.AddComponent<TrailerLogoBeeFlapAnimator>();
            flapAnimator.ConfigureForRuntime(
                renderer,
                flapResourcesFolder,
                flapFramePrefix,
                flapFrameCount,
                flapFramesPerSecond);
        }

        private void CreateSwarmOverlay(Transform parent, Camera gameplayCamera)
        {
            if (swarmSpeciesRegistry == null)
                return;

            GameObject swarmObject = new("IntroSwarmOverlay");
            swarmObject.transform.SetParent(parent, false);
            swarmObject.transform.localPosition = Vector3.zero;
            swarmObject.transform.localScale = Vector3.one;

            TestGameTrailerSwarmOverlay swarmOverlay = swarmObject.AddComponent<TestGameTrailerSwarmOverlay>();
            swarmOverlay.Configure(swarmSpeciesRegistry, gameplayCamera);
            swarmOverlay.PeakReached += HandleSwarmPeakReached;
            _swarmOverlay = swarmOverlay;
        }

        private void HandleSwarmPeakReached()
        {
            if (_blackOverlayRenderer != null)
                StartCoroutine(FadeOutBlackOverlayAfterDelay());
        }

        private IEnumerator FadeOutBlackOverlayAfterDelay()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, blackOverlayHoldAfterPeak));
            yield return FadeOutBlackOverlay();
        }

        private void RestoreGameplayBees()
        {
            if (_gameplayRevealStarted)
                return;

            _gameplayRevealStarted = true;
            ShowGameplayBees();
        }

        private IEnumerator FadeOutBlackOverlay()
        {
            if (_blackOverlayRenderer == null)
                yield break;

            Color startColor = _blackOverlayRenderer.color;
            float duration = Mathf.Max(0.01f, blackOverlayFadeDuration);
            float elapsed = 0f;

            while (elapsed < duration && _blackOverlayRenderer != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Color color = startColor;
                color.a = Mathf.Lerp(startColor.a, 0f, t);
                _blackOverlayRenderer.color = color;
                yield return null;
            }

            if (_blackOverlayRenderer != null)
            {
                Color color = _blackOverlayRenderer.color;
                color.a = 0f;
                _blackOverlayRenderer.color = color;
            }

            if (_blackOverlayObject != null)
                _blackOverlayObject.SetActive(false);
        }

        private void SetGameUiVisible(bool visible)
        {
            if (_gameCanvasRoot == null)
                _gameCanvasRoot = FindGameCanvasRoot();

            if (_gameCanvasRoot != null)
                _gameCanvasRoot.SetActive(visible);

            if (GameUIController.Instance != null && visible)
                GameUIController.Instance.OpenGameUI();
        }

        private static Sprite GetOverlaySprite()
        {
            if (_overlaySprite != null)
                return _overlaySprite;

            _overlaySprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f),
                1f);

            return _overlaySprite;
        }

        private static Camera FindGameplayCamera()
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera camera = cameras[i];
                if (camera != null && camera.isActiveAndEnabled && camera.CompareTag("MainCamera"))
                    return camera;
            }

            return Camera.main;
        }

        private void HideGameplayBees()
        {
            _hiddenBeeRenderers.Clear();

            global::Bee.Bee[] bees = FindObjectsByType<global::Bee.Bee>(FindObjectsSortMode.None);
            for (int i = 0; i < bees.Length; i++)
                HideBeeRenderers(bees[i]);

            global::Bee.QueenBee[] queens = FindObjectsByType<global::Bee.QueenBee>(FindObjectsSortMode.None);
            for (int i = 0; i < queens.Length; i++)
                HideBeeRenderers(queens[i]);
        }

        private void ShowGameplayBees()
        {
            for (int i = 0; i < _hiddenBeeRenderers.Count; i++)
            {
                if (_hiddenBeeRenderers[i] != null)
                    _hiddenBeeRenderers[i].enabled = true;
            }

            _hiddenBeeRenderers.Clear();
        }

        private void HideBeeRenderers(Component beeComponent)
        {
            if (beeComponent == null)
                return;

            SpriteRenderer[] renderers = beeComponent.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null || !renderer.enabled)
                    continue;

                renderer.enabled = false;
                _hiddenBeeRenderers.Add(renderer);
            }
        }

        private static GameObject FindGameCanvasRoot()
        {
            if (GameManager.Instance != null && GameManager.Instance.gameRoot != null)
                return GameManager.Instance.gameRoot;

            GameCanvasObj canvasObj = FindFirstObjectByType<GameCanvasObj>();
            return canvasObj != null ? canvasObj.gameObject : null;
        }
    }
}
