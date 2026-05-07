using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EditSystem
{
    /// <summary>
    /// Always-on building UI:
    ///   HammerButton — the SOLE toggle for edit mode
    ///   SubButtonsMask — height-animated, clips the 3 mode buttons
    ///     ├─ CellModeButton       — switches to Cell mode
    ///     ├─ FurnitureModeButton  — switches to Furniture mode + slides panel in
    ///     └─ WorkbenchModeButton  — switches to Workbench mode + slides panel in
    /// </summary>
    public class SimpleEditModeUIController : MonoBehaviour
    {
        [Header("Hammer Button (the only toggle)")]
        [SerializeField] private Button hammerButton;
        
        [Header("Hammer expansion")]
        [SerializeField] private RectTransform hammerRect;
        [SerializeField] private float hammerClosedHeight = 160f;
        [SerializeField] private float hammerOpenHeight = 640f;
        
        [Header("Mode Button Visuals")]
        [SerializeField] private ModeButton cellModeButtonVisual;
        [SerializeField] private ModeButton furnitureModeButtonVisual;
        [SerializeField] private ModeButton workbenchModeButtonVisual;

        [Header("Sub-buttons (slide down on enter)")]
        [SerializeField] private RectTransform subButtonsMask;
        [SerializeField] private float subButtonsFullHeight = 225f;

        [SerializeField] private Button cellEditModeButton;
        [SerializeField] private Button furnitureEditModeButton;
        [SerializeField] private Button workbenchEditModeButton;

        [Header("Side Panels")]
        [SerializeField] private RectTransform furnitureSidePanel;
        [SerializeField] private RectTransform workbenchSidePanel;
        [SerializeField] private float sidePanelOffscreenX = -250f;

        [Header("Animation")]
        [SerializeField] private float subButtonsDuration = 0.25f;
        [SerializeField] private float sidePanelDuration  = 0.20f;

        // Runtime state
        private RectTransform _activeSidePanel;
        private Coroutine     _subCoroutine;
        private Coroutine     _sideCoroutine;

        #region Unity lifecycle

        private void Awake()
        {
            hammerButton           .onClick.AddListener(ToggleEditMode);
            cellEditModeButton     .onClick.AddListener(() => SwitchMode(EditMode.Cell));
            furnitureEditModeButton.onClick.AddListener(() => SwitchMode(EditMode.Furniture));
            workbenchEditModeButton.onClick.AddListener(() => SwitchMode(EditMode.Workbench));

            subButtonsMask.sizeDelta = new Vector2(subButtonsMask.sizeDelta.x, 0f);
            InitSidePanel(furnitureSidePanel);
            InitSidePanel(workbenchSidePanel);
        }

        private void OnDestroy()
        {
            hammerButton           .onClick.RemoveAllListeners();
            cellEditModeButton     .onClick.RemoveAllListeners();
            furnitureEditModeButton.onClick.RemoveAllListeners();
            workbenchEditModeButton.onClick.RemoveAllListeners();
        }

        #endregion

        #region Button handlers

        private void ToggleEditMode()
        {
            EditingSystemInputHandler.Instance.ToggleEditMode();
        }

        private void SwitchMode(EditMode mode)
        {
            if (!EditingSystemInputHandler.Instance.InEditMode)
            {
                EditingSystemInputHandler.Instance.EnterEditMode(mode);
                return;
            }
 
            EditingSystemInputHandler.Instance.ActivateMode(mode);
            ShowSidePanelForMode(mode);
            UpdateSelectedVisuals(mode);
        }

        #endregion

        #region Public API called by EditingSystemInputHandler

        public void OnEnterEditMode(EditMode mode)
        {
            AnimateSubButtons(open: true);
            ShowSidePanelForMode(mode);
            UpdateSelectedVisuals(mode);
        }
 
        public void OnExitEditMode()
        {
            HideActiveSidePanel(onComplete: () => AnimateSubButtons(open: false));
            // Reset all buttons to off state on exit
            UpdateSelectedVisuals(null);
        }

        #endregion

        #region Side panel logic

        private void ShowSidePanelForMode(EditMode mode)
        {
            RectTransform next = mode switch
            {
                EditMode.Furniture => furnitureSidePanel,
                EditMode.Workbench => workbenchSidePanel,
                _                  => null
            };

            if (next == _activeSidePanel) return;

            HideActiveSidePanel(onComplete: () =>
            {
                if (next != null) OpenSidePanel(next);
            });
        }

        private void OpenSidePanel(RectTransform panel)
        {
            _activeSidePanel = panel;
            panel.gameObject.SetActive(true);
            SetPanelX(panel, sidePanelOffscreenX);
            AnimatePanelX(panel, targetX: 0f, sidePanelDuration);
        }

        private void HideActiveSidePanel(Action onComplete = null)
        {
            if (_activeSidePanel == null)
            {
                onComplete?.Invoke();
                return;
            }

            var panel = _activeSidePanel;
            _activeSidePanel = null;

            AnimatePanelX(panel, sidePanelOffscreenX, sidePanelDuration, onComplete: () =>
            {
                panel.gameObject.SetActive(false);
                onComplete?.Invoke();
            });
        }

        #endregion

        #region Animations

        private void AnimateSubButtons(bool open, Action onComplete = null)
        {
            float maskTarget   = open ? subButtonsFullHeight : 0f;
            float hammerTarget = open ? hammerOpenHeight   : hammerClosedHeight;
    
            if (_subCoroutine != null) StopCoroutine(_subCoroutine);
            _subCoroutine = StartCoroutine(
                AnimateBoth(subButtonsMask, maskTarget, hammerRect, hammerTarget,
                    subButtonsDuration, onComplete));
        }

        private static IEnumerator AnimateBoth(
            RectTransform mask, float maskTargetH,
            RectTransform hammer, float hammerTargetH,
            float duration, Action onDone)
        {
            float maskStartH   = mask.sizeDelta.y;
            float hammerStartH = hammer.sizeDelta.y;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                mask.sizeDelta   = new Vector2(mask.sizeDelta.x,   Mathf.Lerp(maskStartH,   maskTargetH,   t));
                hammer.sizeDelta = new Vector2(hammer.sizeDelta.x, Mathf.Lerp(hammerStartH, hammerTargetH, t));
                yield return null;
            }

            mask.sizeDelta   = new Vector2(mask.sizeDelta.x,   maskTargetH);
            hammer.sizeDelta = new Vector2(hammer.sizeDelta.x, hammerTargetH);
            onDone?.Invoke();
        }

        private void AnimatePanelX(RectTransform rect, float targetX, float duration,
                                    Action onComplete = null)
        {
            if (_sideCoroutine != null) StopCoroutine(_sideCoroutine);
            _sideCoroutine = StartCoroutine(
                AnimateAnchoredX(rect, targetX, duration, onComplete));
        }

        private static IEnumerator AnimateHeight(RectTransform rect, float targetH,
                                                  float duration, Action onDone = null)
        {
            float startH  = rect.sizeDelta.y;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, Mathf.Lerp(startH, targetH, t));
                yield return null;
            }

            rect.sizeDelta = new Vector2(rect.sizeDelta.x, targetH);
            onDone?.Invoke();
        }

        private static IEnumerator AnimateAnchoredX(RectTransform rect, float targetX,
                                                     float duration, Action onDone = null)
        {
            float startX  = rect.anchoredPosition.x;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                rect.anchoredPosition = new Vector2(
                    Mathf.Lerp(startX, targetX, t),
                    rect.anchoredPosition.y);
                yield return null;
            }

            rect.anchoredPosition = new Vector2(targetX, rect.anchoredPosition.y);
            onDone?.Invoke();
        }

        #endregion

        #region Helpers

        private static void InitSidePanel(RectTransform panel) =>
            panel.gameObject.SetActive(false);

        private static void SetPanelX(RectTransform panel, float x) =>
            panel.anchoredPosition = new Vector2(x, panel.anchoredPosition.y);
        
        private void UpdateSelectedVisuals(EditMode? activeMode)
        {
            cellModeButtonVisual     ?.SetSelected(activeMode == EditMode.Cell);
            furnitureModeButtonVisual?.SetSelected(activeMode == EditMode.Furniture);
            workbenchModeButtonVisual?.SetSelected(activeMode == EditMode.Workbench);
        }

        #endregion
    }
}