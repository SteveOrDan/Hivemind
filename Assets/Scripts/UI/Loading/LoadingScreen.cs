using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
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
        [SerializeField] private float progressSpeed = 2f;

        private CanvasGroup _canvasGroup;
        private bool _isShowing;

        private List<ILoadingTask> _tasks = new();
        private float _visualProgress;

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
            _tasks.Clear();
            _visualProgress = 0f;
            progressBar.fillAmount = 0f;

            if (initialTasks != null)
            {
                _tasks.AddRange(initialTasks);
            }

            if (!_isShowing)
            {
                StartCoroutine(ShowCoroutine());
            }
        }

        private IEnumerator ShowCoroutine()
        {
            _isShowing = true;

            if (tipsData != null)
                tipLabel.text = tipsData.GetRandom();

            yield return StartCoroutine(Fade(0f, 1f));

            float startTime = Time.time;

            while (!AllDone() || _visualProgress < 1f)
            {
                float realProgress = CalculateProgress();
                
                if (realProgress > _visualProgress)
                {
                    _visualProgress = Mathf.MoveTowards(_visualProgress, realProgress, Time.deltaTime * progressSpeed);
                }
                
                progressBar.fillAmount = _visualProgress;
                yield return null;
            }

            progressBar.fillAmount = 1f;
            _visualProgress = 1f;

            float elapsed = Time.time - startTime;
            if (elapsed < minimumDisplayTime)
                yield return new WaitForSeconds(minimumDisplayTime - elapsed);

            yield return StartCoroutine(Fade(1f, 0f));

            _isShowing = false;
        }

        private float CalculateProgress()
        {
            if (_tasks.Count == 0) return 1f;

            float progress = 0f;
            foreach (var task in _tasks)
            {
                progress += task.Progress;
            }

            return progress / _tasks.Count;
        }

        private bool AllDone()
        {
            if (_tasks.Count == 0) return true;

            foreach (var task in _tasks)
            {
                if (!task.IsDone) return false;
            }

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
    }
}