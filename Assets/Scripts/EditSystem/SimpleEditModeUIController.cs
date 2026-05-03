using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EditSystem
{
    /// <summary>
    /// Controls the always-on building UI:
    ///   HammerButton (top, always visible) — toggles edit mode on/off
    ///   SubButtonsMask (below, height-animated 0 ↔ subButtonsFullHeight) — clips the 3 mode buttons
    ///     ├─ CellModeButton       — switches to Cell mode (or exits if already in Cell)
    ///     ├─ FurnitureModeButton  — switches to Furniture mode + slides Furniture side panel in
    ///     └─ WorkbenchModeButton  — switches to Workbench mode + slides Workbench side panel in
    ///
    /// Exit paths: hammer button (toggle), E key, clicking Cell while already in Cell mode.
    /// </summary>
    public class SimpleEditModeUIController : MonoBehaviour
    {
        // ── Hammer button ────────────────────────────────────────────────────
        [Header("Hammer Button (always visible, toggles edit mode)")]
        [SerializeField] private Button hammerButton;

        // ── Sliding sub-buttons ──────────────────────────────────────────────
        [Header("Sub-buttons (slide down on enter)")]
        [Tooltip("Empty GameObject with RectMask2D. Its height animates from 0 → subButtonsFullHeight.")]
        [SerializeField] private RectTransform subButtonsMask;

        [Tooltip("Total pixel height of the three mode buttons combined (e.g. 3 × 75 = 225).")]
        [SerializeField] private float subButtonsFullHeight = 225f;

        [SerializeField] private Button cellEditModeButton;
        [SerializeField] private Button furnitureEditModeButton;
        [SerializeField] private Button workbenchEditModeButton;

        // ── Side panels ───────────────────────────────────────────────────────
        [Header("Side Panels")]
        [SerializeField] private RectTransform furnitureSidePanel;
        [SerializeField] private RectTransform workbenchSidePanel;

        [Tooltip("Negative X (px) where each side panel parks when hidden. Use −panelWidth.")]
        [SerializeField] private float sidePanelOffscreenX = -250f;

        // ── Animation ────────────────────────────────────────────────────────
        [Header("Animation")]
        [SerializeField] private float subButtonsDuration = 0.25f;
        [SerializeField] private float sidePanelDuration  = 0.20f;

        // ── Runtime state ────────────────────────────────────────────────────
        private EditMode      _activeMode;
        private bool          _isInEditMode;
        private RectTransform _activeSidePanel;
        private Coroutine     _subCoroutine;
        private Coroutine     _sideCoroutine;

        // Cached delegates so OnDestroy can remove the exact same instances
        private Action _hammerHandler;
        private Action _cellHandler;
        private Action _furnitureHandler;
        private Action _workbenchHandler;

        // ─────────────────────────────────────────────────────────────────────
        #region Unity lifecycle

        private void Awake()
        {
            _hammerHandler    = () => EditingSystemInputHandler.Instance.ToggleEditMode();
            _cellHandler      = OnCellButtonClicked;
            _furnitureHandler = () => OnSwitchMode(EditMode.Furniture);
            _workbenchHandler = () => OnSwitchMode(EditMode.Workbench);

            hammerButton           .onClick.AddListener(() => _hammerHandler());
            cellEditModeButton     .onClick.AddListener(() => _cellHandler());
            furnitureEditModeButton.onClick.AddListener(() => _furnitureHandler());
            workbenchEditModeButton.onClick.AddListener(() => _workbenchHandler());

            // Start collapsed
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

        // ─────────────────────────────────────────────────────────────────────
        #region Public API called by EditingSystemInputHandler

        public void OnEnterEditMode(EditMode mode)
        {
            _isInEditMode = true;
            _activeMode   = mode;
            AnimateSubButtons(open: true);
            ShowSidePanelForMode(mode);
        }

        public void OnExitEditMode()
        {
            _isInEditMode = false;
            HideActiveSidePanel(onComplete: () => AnimateSubButtons(open: false));
        }

        #endregion

        // ─────────────────────────────────────────────────────────────────────
        #region Button callbacks

        private void OnCellButtonClicked()
        {
            // Clicking Cell while already in Cell mode exits edit mode entirely.
            if (_isInEditMode && _activeMode == EditMode.Cell)
                EditingSystemInputHandler.Instance.ExitEditMode();
            else
                OnSwitchMode(EditMode.Cell);
        }

        private void OnSwitchMode(EditMode mode)
        {
            _activeMode = mode;
            EditingSystemInputHandler.Instance.ActivateMode(mode);
            ShowSidePanelForMode(mode);
        }

        #endregion

        // ─────────────────────────────────────────────────────────────────────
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

        // ─────────────────────────────────────────────────────────────────────
        #region Animations

        private void AnimateSubButtons(bool open, Action onComplete = null)
        {
            float target = open ? subButtonsFullHeight : 0f;
            if (_subCoroutine != null) StopCoroutine(_subCoroutine);
            _subCoroutine = StartCoroutine(
                AnimateHeight(subButtonsMask, target, subButtonsDuration, onComplete));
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

        // ─────────────────────────────────────────────────────────────────────
        #region Helpers

        private static void InitSidePanel(RectTransform panel) =>
            panel.gameObject.SetActive(false);

        private static void SetPanelX(RectTransform panel, float x) =>
            panel.anchoredPosition = new Vector2(x, panel.anchoredPosition.y);

        #endregion
    }
}