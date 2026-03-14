using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UI.Loading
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

        private CanvasGroup _canvasGroup;
        private bool _isShowing;

        private List<ILoadable> _loadables = new();
        private bool[] _eventsCompleted;
        private int _totalSlots;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            _canvasGroup = GetComponentInParent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }

        public void InitializeLoading(List<ILoadable> loadables, List<UnityEvent> loadEvents)
        {
            _loadables = loadables ?? new List<ILoadable>();
            foreach (var loadable in _loadables)
            {
                loadable.Reset();
            }

            _eventsCompleted = new bool[loadEvents?.Count ?? 0];
            _totalSlots = _loadables.Count + _eventsCompleted.Length;

            if (loadEvents != null)
            {
                for (int i = 0; i < loadEvents.Count; i++)
                {
                    int index = i;
                    loadEvents[i].AddListener(() => _eventsCompleted[index] = true);
                }
            }

            progressBar.fillAmount = 0f;

            if (_isShowing) return;

            StartCoroutine(ShowCoroutine());
        }

        private IEnumerator ShowCoroutine()
        {
            _isShowing = true;

            if (tipsData != null)
                tipLabel.text = tipsData.GetRandom();

            yield return StartCoroutine(Fade(0f, 1f));

            float startTime = Time.time;

            while (!AllDone())
            {
                progressBar.fillAmount = CalculateProgress();
                yield return null;
            }

            progressBar.fillAmount = 1f;

            float elapsed = Time.time - startTime;
            if (elapsed < minimumDisplayTime)
                yield return new WaitForSeconds(minimumDisplayTime - elapsed);

            yield return StartCoroutine(Fade(1f, 0f));

            _isShowing = false;
        }

        private float CalculateProgress()
        {
            if (_totalSlots == 0) return 1f;

            float slotSize = 1f / _totalSlots;
            float progress = 0f;

            foreach (var loadable in _loadables)
                progress += loadable.InitProgress * slotSize;

            foreach (bool completed in _eventsCompleted)
                if (completed) progress += slotSize;

            return progress;
        }

        private bool AllDone()
        {
            foreach (var loadable in _loadables)
                if (!loadable.IsInitialized) return false;

            foreach (bool completed in _eventsCompleted)
                if (!completed) return false;

            return true;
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
        
        public void Cancel()
        {
            if (!_isShowing) return;
            StopAllCoroutines();
            _isShowing = false;
            StartCoroutine(Fade(1f, 0f));
        }
    }
}