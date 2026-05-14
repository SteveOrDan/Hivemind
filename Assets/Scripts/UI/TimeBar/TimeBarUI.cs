using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UI.TimeBar
{
    /// <summary>
    ///     Top-of-screen UI: season icon + holder tint, three speed buttons.
    ///     Left   = 2× toggle  (clicking again returns to 1×)
    ///     Center = play / pause toggle (resumes at the previously active speed)
    ///     Right  = 3× toggle  (clicking again returns to 1×)
    ///     2× and 3× are mutually exclusive. The center button shows the Pause
    ///     sprite while playing and the Play_1x sprite while paused.
    ///     Day-tile sliding lives in TimeBarTileStrip.
    /// </summary>
    public class TimeBarUI : MonoBehaviour
    {
        public enum Season
        {
            Spring,
            Summer,
            Autumn,
            Winter
        }

        // ─── Season icon ──────────────────────────────────────────────

        [Header("Season icon")] [SerializeField]
        private Image seasonIconImage;

        [SerializeField] private Sprite springSprite;
        [SerializeField] private Sprite summerSprite;
        [SerializeField] private Sprite autumnSprite;
        [SerializeField] private Sprite winterSprite;

        // ─── Season holder color tint ─────────────────────────────────

        [Header("Season holder (tinted by season)")]
        [Tooltip("The Image whose color is set per season — point this at the grey semi-circle (SeasonHolder).")]
        [SerializeField]
        private Image seasonHolderImage;

        [SerializeField] private Color springColor = new(0.55f, 0.85f, 0.45f);
        [SerializeField] private Color summerColor = new(1.00f, 0.82f, 0.20f);
        [SerializeField] private Color autumnColor = new(0.92f, 0.50f, 0.18f);
        [SerializeField] private Color winterColor = new(0.62f, 0.86f, 1.00f);

        // ─── Speed buttons ────────────────────────────────────────────

        [Header("Speed buttons (left=2x, center=play/pause, right=3x)")] [SerializeField]
        private Button leftButton; // 2× toggle

        [SerializeField] private Button centerButton; // play / pause
        [SerializeField] private Button rightButton; // 3× toggle

        [Header("Speed-button icon Images (the Image child of each Button)")] [SerializeField]
        private Image leftButtonIcon;

        [SerializeField] private Image centerButtonIcon;
        [SerializeField] private Image rightButtonIcon;

        [Header("Button sprites")] [SerializeField]
        private Sprite play1xSprite; // shown on center while paused

        [SerializeField] private Sprite play2xSprite; // shown on left  always
        [SerializeField] private Sprite play3xSprite; // shown on right always
        [SerializeField] private Sprite pauseSprite; // shown on center while playing

        [Header("Active / inactive tint for left & right buttons")] [SerializeField]
        private Color activeButtonTint = Color.white;

        [SerializeField] private Color inactiveButtonTint = new(1f, 1f, 1f, 0.55f);

        // ─── Initial state ────────────────────────────────────────────

        [Header("Initial state")] [SerializeField]
        private Season initialSeason = Season.Spring;

        [SerializeField] [Range(1, 3)] private int initialSpeed = 1;
        [SerializeField] private bool startPlaying = true;

        [HideInInspector] public UnityEvent<int> onSpeedChanged;
        [HideInInspector] public UnityEvent<bool> onPlayPauseChanged;
        [HideInInspector] public UnityEvent<Season> onSeasonChanged;

        // ─── Public state ─────────────────────────────────────────────

        public int CurrentSpeed { get; private set; } // 1, 2 or 3
        public bool IsPlaying { get; private set; }
        public Season CurrentSeason { get; private set; }

        // ─── Lifecycle ────────────────────────────────────────────────

        private void Awake()
        {
            CurrentSpeed = Mathf.Clamp(initialSpeed, 1, 3);
            IsPlaying = startPlaying;
            CurrentSeason = initialSeason;
        }

        private void OnEnable()
        {
            if (leftButton) leftButton.onClick.AddListener(OnLeftClicked);
            if (centerButton) centerButton.onClick.AddListener(OnCenterClicked);
            if (rightButton) rightButton.onClick.AddListener(OnRightClicked);
            RefreshUI();
        }

        private void OnDisable()
        {
            if (leftButton) leftButton.onClick.RemoveListener(OnLeftClicked);
            if (centerButton) centerButton.onClick.RemoveListener(OnCenterClicked);
            if (rightButton) rightButton.onClick.RemoveListener(OnRightClicked);
        }

#if UNITY_EDITOR
        // Live-preview the initial state in the Inspector without entering Play mode.
        private void OnValidate()
        {
            if (Application.isPlaying) return;
            CurrentSpeed = Mathf.Clamp(initialSpeed, 1, 3);
            IsPlaying = startPlaying;
            CurrentSeason = initialSeason;
            RefreshUI();
        }
#endif

        // ─── Click handlers ───────────────────────────────────────────

        // Left = 2×: exclusive toggle.
        //  - Click while at 2× → back to 1×
        //  - Click while at 1× or 3× → switch to 2×
        private void OnLeftClicked()
        {
            CurrentSpeed = CurrentSpeed == 2 ? 1 : 2;
            onSpeedChanged?.Invoke(CurrentSpeed);
            RefreshButtonIcons();
        }

        // Right = 3×: same logic, exclusive with 2×.
        private void OnRightClicked()
        {
            CurrentSpeed = CurrentSpeed == 3 ? 1 : 3;
            onSpeedChanged?.Invoke(CurrentSpeed);
            RefreshButtonIcons();
        }

        // Center = play/pause. Resumes at whatever speed was active.
        private void OnCenterClicked()
        {
            IsPlaying = !IsPlaying;
            onPlayPauseChanged?.Invoke(IsPlaying);
            RefreshButtonIcons();
        }

        // ─── Public API ───────────────────────────────────────────────

        public void SetSeason(Season s)
        {
            if (CurrentSeason == s) return;
            CurrentSeason = s;
            RefreshSeasonVisuals();
            onSeasonChanged?.Invoke(s);
        }

        public void SetPaused(bool paused)
        {
            if (IsPlaying == !paused) return;
            IsPlaying = !paused;
            onPlayPauseChanged?.Invoke(IsPlaying);
            RefreshButtonIcons();
        }

        public void SetSpeed(int speed)
        {
            speed = Mathf.Clamp(speed, 1, 3);
            if (CurrentSpeed == speed) return;
            CurrentSpeed = speed;
            onSpeedChanged?.Invoke(speed);
            RefreshButtonIcons();
        }

        /// <summary>Used by TimeBarTileStrip to color tiles.</summary>
        public Color GetColorForSeason(Season s)
        {
            return s switch
            {
                Season.Spring => springColor,
                Season.Summer => summerColor,
                Season.Autumn => autumnColor,
                Season.Winter => winterColor,
                _ => Color.white
            };
        }

        // ─── Visual refresh ───────────────────────────────────────────

        private void RefreshUI()
        {
            RefreshSeasonVisuals();
            RefreshButtonIcons();
        }

        private void RefreshSeasonVisuals()
        {
            if (seasonIconImage)
                seasonIconImage.sprite = CurrentSeason switch
                {
                    Season.Spring => springSprite,
                    Season.Summer => summerSprite,
                    Season.Autumn => autumnSprite,
                    Season.Winter => winterSprite,
                    _ => springSprite
                };

            if (seasonHolderImage)
                seasonHolderImage.color = GetColorForSeason(CurrentSeason);
        }

        private void RefreshButtonIcons()
        {
            // Center: pause while playing, play1 while paused.
            if (centerButtonIcon)
                centerButtonIcon.sprite = IsPlaying ? pauseSprite : play1xSprite;

            // Left: always Play_2x sprite, tinted by whether 2× is active.
            if (leftButtonIcon)
            {
                leftButtonIcon.sprite = play2xSprite;
                leftButtonIcon.color = CurrentSpeed == 2 ? activeButtonTint : inactiveButtonTint;
            }

            // Right: always Play_3x sprite, tinted by whether 3× is active.
            if (rightButtonIcon)
            {
                rightButtonIcon.sprite = play3xSprite;
                rightButtonIcon.color = CurrentSpeed == 3 ? activeButtonTint : inactiveButtonTint;
            }
        }
    }
}