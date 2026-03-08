using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.LoadingScreen
{
    public class LoadingScreen : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Image progressBar;
        [SerializeField] private TextMeshProUGUI tipLabel;

        [Header("Tips")]
        [SerializeField] private LoadingTipsData tipsData;

        [Header("Timing")]
        [SerializeField] private float minimumDisplayTime = 1.5f;
        [SerializeField] private float fadeDuration = 0.5f;
        
        private CanvasGroup _canvasGroup;

        public bool IsShowing => _canvasGroup.alpha > 0f;
        public bool IsFadedIn { get; private set; }
        
        private void Awake()
        {
            _canvasGroup = GetComponentInParent<CanvasGroup>();

            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
        }

        public void Show(System.Func<float> getProgress, System.Func<bool> isDone)
        {
            progressBar.fillAmount = 0f;
            
            StartCoroutine(ShowCoroutine(getProgress, isDone));
        }
        
        private IEnumerator ShowCoroutine(System.Func<float> getProgress, System.Func<bool> isDone)
        {
            IsFadedIn = false;
            
            if (tipsData != null)
                tipLabel.text = tipsData.GetRandom();

            // Fade in
            yield return StartCoroutine(Fade(0f, 1f));
            IsFadedIn = true;

            float startTime = Time.time;

            while (!isDone())
            {
                progressBar.fillAmount = getProgress();
                yield return null;
            }

            progressBar.fillAmount = 1f;

            // Enforce minimum display time
            float elapsed = Time.time - startTime;
            if (elapsed < minimumDisplayTime)
                yield return new WaitForSeconds(minimumDisplayTime - elapsed);

            // Fade out
            yield return StartCoroutine(Fade(1f, 0f));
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