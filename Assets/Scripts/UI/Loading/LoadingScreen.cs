using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Loading
{
    public class LoadingScreen : MonoBehaviour
    {
        [Header("UI References")] [SerializeField]
        private Image progressBar;

        [SerializeField] private TextMeshProUGUI titleLabel;
        [SerializeField] private TextMeshProUGUI tipLabel;

        [Header("Tips")] [SerializeField] private LoadingTipsData tipsData;

        [Header("Timing")] [SerializeField] private float minimumDisplayTime = 1.5f;

        [SerializeField] private float fadeDuration = 0.5f;
        [SerializeField] private float progressSpeed = 2f;

        private const float StallTimeout = 30f;
        private const float MessageTime = 3f;

        private CanvasGroup _canvasGroup;
        private bool _isShowing;
        private float _messageUntil;

        private readonly List<ILoadingTask> _tasks = new();
        private float _visualProgress;
        public static LoadingScreen Instance { get; private set; }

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

        public void BeginLoadingProcess(List<ILoadingTask> initialTasks)
        {
            SetTitle();
            _tasks.Clear();
            _visualProgress = 0f;
            progressBar.fillAmount = 0f;

            if (initialTasks != null) _tasks.AddRange(initialTasks);

            if (!_isShowing) StartCoroutine(ShowCoroutine());
        }

        public void SetTitle(string title = "LOADING...")
        {
            titleLabel.text = title;
        }

        /// Stops waiting, shows the reason to the player, then closes the screen.
        public void Cancel(string message)
        {
            _tasks.Clear();
            tipLabel.text = message;
            _messageUntil = Time.unscaledTime + MessageTime;
        }

        private IEnumerator ShowCoroutine()
        {
            _isShowing = true;
            _messageUntil = 0f;

            if (tipsData != null)
                tipLabel.text = tipsData.GetRandom();

            yield return StartCoroutine(Fade(0f, 1f));

            var startTime = Time.unscaledTime;
            var lastProgress = -1f;
            var lastProgressTime = startTime;

            while (!AllDone() || _visualProgress < 1f)
            {
                var realProgress = CalculateProgress();

                if (!Mathf.Approximately(realProgress, lastProgress))
                {
                    lastProgress = realProgress;
                    lastProgressTime = Time.unscaledTime;
                }
                else if (!AllDone() && Time.unscaledTime - lastProgressTime > StallTimeout)
                {
                    Cancel("This is taking too long. Check your connection and try again.");
                }

                if (realProgress > _visualProgress)
                    _visualProgress = Mathf.MoveTowards(_visualProgress, realProgress, Time.unscaledDeltaTime * progressSpeed);

                progressBar.fillAmount = _visualProgress;
                yield return null;
            }

            progressBar.fillAmount = 1f;
            _visualProgress = 1f;

            var elapsed = Time.unscaledTime - startTime;
            if (elapsed < minimumDisplayTime)
                yield return new WaitForSecondsRealtime(minimumDisplayTime - elapsed);

            while (Time.unscaledTime < _messageUntil) yield return null;

            yield return StartCoroutine(Fade(1f, 0f));

            _isShowing = false;
        }

        private float CalculateProgress()
        {
            if (_tasks.Count == 0) return 1f;

            var progress = 0f;
            foreach (var task in _tasks) progress += task.Progress;

            return progress / _tasks.Count;
        }

        private bool AllDone()
        {
            if (_tasks.Count == 0) return true;

            foreach (var task in _tasks)
                if (!task.IsDone)
                    return false;

            return true;
        }

        private IEnumerator Fade(float from, float to)
        {
            _canvasGroup.blocksRaycasts = true;
            var elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
                yield return null;
            }

            _canvasGroup.alpha = to;
            _canvasGroup.blocksRaycasts = to > 0f;
        }
    }
}