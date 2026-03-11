using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.LoadingScreen
{
    public class LoadingScreen : MonoBehaviour
    {
        public static LoadingScreen Instance { get; private set; }
        
        [Header("UI References")]
        [SerializeField] private Image progressBar;
        [SerializeField] private TextMeshProUGUI tipLabel;

        [Header("Tips")]
        [SerializeField] private LoadingTipsData tipsData;

        [Header("Timing")]
        [SerializeField] private float minimumDisplayTime = 1.5f;
        [SerializeField] private float fadeDuration = 0.5f;
        
        private Func<float> _getProgress;
        private Func<bool> _isDone;
        private bool _isShowing;
        
        private CanvasGroup _canvasGroup;

        public bool IsShowing => _canvasGroup.alpha > 0f;
        public bool IsFadedIn { get; private set; }
        
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            
            _canvasGroup = GetComponentInParent<CanvasGroup>();

            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }

        public void Show(Func<float> getProgress, Func<bool> isDone)
        {
            progressBar.fillAmount = 0f;

            _getProgress = getProgress;
            _isDone = isDone;

            if (_isShowing) return;

            StartCoroutine(ShowCoroutine());
        }

        private IEnumerator ShowCoroutine()
        {
            _isShowing = true;
            IsFadedIn = false;

            if (tipsData != null)
                tipLabel.text = tipsData.GetRandom();

            yield return StartCoroutine(Fade(0f, 1f));
            IsFadedIn = true;

            float startTime = Time.time;

            while (!_isDone())
            {
                progressBar.fillAmount = _getProgress();
                yield return null;
            }

            progressBar.fillAmount = 1f;

            float elapsed = Time.time - startTime;
            if (elapsed < minimumDisplayTime)
                yield return new WaitForSeconds(minimumDisplayTime - elapsed);

            yield return StartCoroutine(Fade(1f, 0f));

            _isShowing = false;
        }

        private IEnumerator Fade(float from, float to)
        {
            _canvasGroup.blocksRaycasts = true;
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
                yield return null;
            }

            _canvasGroup.alpha = to;
            _canvasGroup.blocksRaycasts = to > 0f;
        }

        public void Hide()
        {
            StartCoroutine(Fade(1f, 0f));
        }
        
        public void UpdateCallbacks(Func<float> getProgress, Func<bool> isDone)
        {
            _getProgress = getProgress;
            _isDone = isDone;
        }
    }
}