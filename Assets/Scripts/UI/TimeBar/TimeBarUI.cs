using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace UI.TimeBar
{
    /// <summary>
    ///     Top-of-screen UI: season icon + holder tint, three speed buttons.
    ///     Left   = 2x toggle  (clicking again returns to 1x)
    ///     Center = play / pause toggle (does NOT change speed)
    ///     Right  = 3x toggle  (clicking again returns to 1x)
    ///
    ///     Refactor: this script is now a pure VIEWER of <see cref="TimeManager" />.
    ///     The actual click->mutation wiring lives on the three buttons in the scene,
    ///     which call <see cref="Input.TimeSpeedButton.ApplyTimeScale" /> and
    ///     <see cref="TimePauseButton.ApplyPauseState" /> directly on
    ///     <c>TimeManager.Instance</c>.
    ///
    ///     TimeBarUI subscribes to <c>TimeManager</c> events and refreshes its
    ///     button icons / tints whenever the time state changes (locally, via UI,
    ///     or via network update from the host). This means:
    ///       - Pause and speed never conflict (no internal mirrored state to drift).
    ///       - When the host changes speed/pause, every client's TimeBarUI updates.
    ///       - When a client clicks a speed button, TimeManager routes through a
    ///         ServerRpc, the host updates the NetworkVariable, every TimeBarUI
    ///         on every client repaints.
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
        // Clicks are wired in the scene via the buttons' onClick UnityEvents
        // pointing at TimeSpeedButton.ApplyTimeScale / TimePauseButton.ApplyPauseState.
        // These fields are kept so the scene's existing references stay valid;
        // this script doesn't subscribe to onClick anymore (single-handler rule
        // avoids double-fire conflicts).
        [Header("Speed buttons (left=2x, center=play/pause, right=3x)")] [SerializeField]
        private Button leftButton;

        [SerializeField] private Button centerButton;
        [SerializeField] private Button rightButton;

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
        // NOTE: there's no "initialSeason" field anymore. The season is fully
        // derived from TimeManager.CurrentDay + the calendar rules on TimeManager
        // (DaysPerSeason, InitialDayOfYearOffset). Edit those on TimeManager and
        // both the UI icon and the tile-strip colors update consistently.

        // ─── Public events (kept for external subscribers) ────────────

        [HideInInspector] public UnityEvent<int> onSpeedChanged;
        [HideInInspector] public UnityEvent<bool> onPlayPauseChanged;
        [HideInInspector] public UnityEvent<Season> onSeasonChanged;

        // ─── Public state ─────────────────────────────────────────────
        // These are now COMPUTED from TimeManager, not stored locally.

        public int CurrentSpeed => TimeManager.Instance != null
            ? TimeManager.Instance.CurrentTimeScale
            : 1;

        public bool IsPlaying => TimeManager.Instance == null || !TimeManager.Instance.IsPaused;

        public Season CurrentSeason => TimeManager.Instance != null
            ? (Season)TimeManager.Instance.CurrentSeasonIndex
            : Season.Spring;

        // ─── Hook bookkeeping ─────────────────────────────────────────

        private bool _timeManagerHooked;
        private int _lastSeenSpeed;
        private bool _lastSeenIsPaused;
        private int _lastSeenSeasonIndex = -1;

        // ─── Lifecycle ────────────────────────────────────────────────

        private void Awake()
        {
            // Niente piu da impostare in locale: la stagione/velocita/pausa
            // sono derivate dal TimeManager, che le possiede in modo autoritativo.
        }

        private void OnEnable()
        {
            TryHookTimeManager();
            RefreshUI();
        }

        private void OnDisable()
        {
            UnhookTimeManager();
        }

        private void OnDestroy()
        {
            UnhookTimeManager();
        }

        private void Update()
        {
            // TimeManager is a NetworkBehaviour — its singleton might not be ready
            // on the first frame, especially on clients waiting for the network spawn.
            // Keep trying until we hook in.
            if (!_timeManagerHooked)
                TryHookTimeManager();
        }

#if UNITY_EDITOR
        // Live-preview the season icon in the Inspector. With no local stored
        // state, this just repaints based on whatever CurrentSeason resolves to
        // (Spring fallback when not in Play mode and TimeManager isn't running).
        private void OnValidate()
        {
            if (Application.isPlaying) return;
            RefreshUI();
        }
#endif

        // ─── TimeManager subscription ─────────────────────────────────

        private void TryHookTimeManager()
        {
            if (_timeManagerHooked) return;
            if (TimeManager.Instance == null) return;

            TimeManager.Instance.OnPauseChanged += HandleManagerPauseChanged;
            TimeManager.Instance.OnTimeScaleChanged += HandleManagerSpeedChanged;
            TimeManager.Instance.OnDayChanged += HandleManagerDayChanged;
            _timeManagerHooked = true;

            // Initial pickup so the UI starts in sync.
            _lastSeenSpeed = TimeManager.Instance.CurrentTimeScale;
            _lastSeenIsPaused = TimeManager.Instance.IsPaused;
            _lastSeenSeasonIndex = TimeManager.Instance.CurrentSeasonIndex;
            RefreshUI();
        }

        private void UnhookTimeManager()
        {
            if (!_timeManagerHooked) return;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnPauseChanged -= HandleManagerPauseChanged;
                TimeManager.Instance.OnTimeScaleChanged -= HandleManagerSpeedChanged;
                TimeManager.Instance.OnDayChanged -= HandleManagerDayChanged;
            }

            _timeManagerHooked = false;
        }

        private void HandleManagerPauseChanged(bool paused)
        {
            if (_lastSeenIsPaused == paused) return;
            _lastSeenIsPaused = paused;
            onPlayPauseChanged?.Invoke(!paused);
            RefreshButtonIcons();
        }

        private void HandleManagerSpeedChanged(int newScale)
        {
            if (_lastSeenSpeed == newScale) return;
            _lastSeenSpeed = newScale;
            onSpeedChanged?.Invoke(newScale);
            RefreshButtonIcons();
        }

        private void HandleManagerDayChanged(int newDay)
        {
            // The day rolled over -> the derived season may have rolled with it.
            // Refresh visuals always (cheap), but only fire onSeasonChanged when
            // the season actually changes.
            var newSeasonIndex = TimeManager.Instance != null
                ? TimeManager.Instance.CurrentSeasonIndex
                : 0;

            if (_lastSeenSeasonIndex != newSeasonIndex)
            {
                _lastSeenSeasonIndex = newSeasonIndex;
                onSeasonChanged?.Invoke((Season)newSeasonIndex);
            }

            RefreshSeasonVisuals();
        }

        // ─── Public API (still useful for external callers / debug) ───

        // Convenience wrappers that go through TimeManager (and therefore are
        // network-synced if TimeManager is spawned).
        public void SetPaused(bool paused)
        {
            if (TimeManager.Instance == null) return;
            TimeManager.Instance.SetPaused(paused);
        }

        public void SetSpeed(int speed)
        {
            if (TimeManager.Instance == null) return;
            TimeManager.Instance.SetTimeScale(speed);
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
            var currentSpeed = CurrentSpeed;
            var isPlaying = IsPlaying;

            // Center: pause icon while playing, play1 icon while paused.
            if (centerButtonIcon)
                centerButtonIcon.sprite = isPlaying ? pauseSprite : play1xSprite;

            // Left: always Play_2x sprite, tinted by whether 2x is active.
            if (leftButtonIcon)
            {
                leftButtonIcon.sprite = play2xSprite;
                leftButtonIcon.color = currentSpeed == 2 ? activeButtonTint : inactiveButtonTint;
            }

            // Right: always Play_3x sprite, tinted by whether 3x is active.
            if (rightButtonIcon)
            {
                rightButtonIcon.sprite = play3xSprite;
                rightButtonIcon.color = currentSpeed == 3 ? activeButtonTint : inactiveButtonTint;
            }
        }
    }
}