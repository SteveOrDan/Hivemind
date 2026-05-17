using UnityEngine;
using UnityEngine.UI;

namespace UI.TimeBar
{
    /// <summary>
    ///     Two synchronized day-tile strips that flank the SeasonHolder.
    ///     PAST STRIP    [ -5 | -4 | -3 | -2 | -1 | today* ]   --|
    ///                                                           | today is hidden
    ///     FUTURE STRIP                                  [ +1 | +2 | +3 | +4 | +5 | +6* ]
    ///                                                                                 +6 excess
    ///     Both strips slide leftward at exactly one tile-width per game day.
    ///
    ///     Refactor: this strip no longer runs its own day clock. The day number and
    ///     sub-day progress are read every frame from <see cref="TimeManager.Instance" />,
    ///     so day length, pause, and speed are governed by the global game time.
    ///     A bee's "day" and the tile-strip's "day" are now literally the same value.
    /// </summary>
    [DisallowMultipleComponent]
    public class TimeBarTileStrip : MonoBehaviour
    {
        // ─── References ───────────────────────────────────────────────

        [Header("References")] [SerializeField]
        private TimeBarUI timeBarUI;

        [Tooltip("Empty RectTransform under ProgressBarHolder. Tiles for past days will be spawned as its children.")]
        [SerializeField]
        private RectTransform pastStripContainer;

        [Tooltip("Empty RectTransform under ProgressBarHolder. Tiles for future days will be spawned as its children.")]
        [SerializeField]
        private RectTransform futureStripContainer;

        [Tooltip("The day-tile sprite (TimeBar_1).")] [SerializeField]
        private Sprite tileSprite;

        // ─── Layout ───────────────────────────────────────────────────

        [Header("Layout (in Unity units — 4x the native pixel size)")]
        [Tooltip(
            "Width of one tile and the spacing between adjacent tiles. Set to 64 if your sprites render at 4x scale.")]
        [SerializeField]
        private float tileWidth = 64f;

        [SerializeField] private float tileHeight = 16f;
        [Min(1)] [SerializeField] private int pastDaysVisible = 5;
        [Min(1)] [SerializeField] private int futureDaysVisible = 5;

        [Tooltip("Vertical offset (Y) of every tile inside its strip container.")] [SerializeField]
        private float verticalOffset;

        // ─── Calendar ─────────────────────────────────────────────────
        // NOTE: calendar rules (daysPerSeason, initial day-of-year offset, day length)
        // live on TimeManager — there's only one place to change them. This script
        // just reads from TimeManager.Instance every frame.

        // ─── Internal state ───────────────────────────────────────────

        // Past tiles: index 0 = -pastDaysVisible (leftmost),
        //             index pastDaysVisible = 0 (today, last excess on the right)
        private Image[] pastTiles;

        // Future tiles: index 0 = +1 (leftmost, just right of holder),
        //               index futureDaysVisible = +(futureDaysVisible+1) (right excess)
        private Image[] futureTiles;
        private bool _hookedDayChanged;

        // Fallback values used only when TimeManager.Instance is null (before
        // network spawn). Match the TimeManager defaults so the very first frame
        // looks reasonable even before the manager hooks up.
        private const int FallbackDaysPerSeason = 60;
        private const int FallbackInitialDayOffset = 0;

        private int DaysPerSeason => TimeManager.Instance != null
            ? TimeManager.Instance.DaysPerSeason
            : FallbackDaysPerSeason;

        private int InitialDayOfYearOffset => TimeManager.Instance != null
            ? TimeManager.Instance.InitialDayOfYearOffset
            : FallbackInitialDayOffset;

        private int YearLength => DaysPerSeason * TimeManager.SeasonsPerYear;

        // Read-only props (derived live from TimeManager, no internal counters).
        public int CurrentDayOfYear => GetCurrentDayOfYearFromManager();
        public float DayProgress => TimeManager.Instance != null ? TimeManager.Instance.DayProgress : 0f;

        // ─── Lifecycle ────────────────────────────────────────────────

        private void Start()
        {
            if (!timeBarUI || !pastStripContainer || !futureStripContainer || !tileSprite)
            {
                Debug.LogError("[TimeBarTileStrip] Missing required references.", this);
                enabled = false;
                return;
            }

            SpawnTiles();
            UpdateAllTilePositions();
            UpdateAllTileColors();
        }

        private void OnDestroy()
        {
            UnhookFromTimeManager();
        }

        private void Update()
        {
            // Try to subscribe to OnDayChanged whenever TimeManager becomes available.
            // We don't need OnDayChanged for the sliding animation (that's driven by
            // DayProgress every frame), but it's a cheap way to repaint tile *colors*
            // exactly once when the day rolls — which is when seasons change.
            if (!_hookedDayChanged)
                TryHookTimeManager();

            UpdateAllTilePositions();
        }

        // ─── TimeManager hook ─────────────────────────────────────────

        private void TryHookTimeManager()
        {
            if (_hookedDayChanged) return;
            if (TimeManager.Instance == null) return;

            TimeManager.Instance.OnDayChanged += HandleDayChanged;
            _hookedDayChanged = true;

            // Initial sync: repaint colors for the day we landed on.
            // TimeBarUI hooks OnDayChanged on its own, so the season icon
            // is refreshed there — we don't push it from here anymore.
            UpdateAllTileColors();
        }

        private void UnhookFromTimeManager()
        {
            if (!_hookedDayChanged) return;
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
            _hookedDayChanged = false;
        }

        private void HandleDayChanged(int newDay)
        {
            UpdateAllTileColors();
        }

        // ─── Day-of-year mapping ──────────────────────────────────────

        // TimeManager.CurrentDay starts at 1 and is monotonic.
        // We map it to a 0-based day-of-year, offset by InitialDayOfYearOffset
        // (which lives on TimeManager — single source of truth).
        private int GetCurrentDayOfYearFromManager()
        {
            if (TimeManager.Instance == null)
                return Mod(InitialDayOfYearOffset, YearLength);

            var absoluteDay = TimeManager.Instance.CurrentDay - 1; // 0-based
            return Mod(InitialDayOfYearOffset + absoluteDay, YearLength);
        }

        // ─── Spawning ─────────────────────────────────────────────────

        private void SpawnTiles()
        {
            ClearChildren(pastStripContainer);
            pastTiles = new Image[pastDaysVisible + 1]; // +1 = today excess
            for (var i = 0; i < pastTiles.Length; i++)
                pastTiles[i] = CreateTile($"PastTile_{i}", pastStripContainer);

            ClearChildren(futureStripContainer);
            futureTiles = new Image[futureDaysVisible + 1]; // +1 = +6 buffer excess
            for (var j = 0; j < futureTiles.Length; j++)
                futureTiles[j] = CreateTile($"FutureTile_{j}", futureStripContainer);
        }

        private Image CreateTile(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(tileWidth, tileHeight);

            var img = go.GetComponent<Image>();
            img.sprite = tileSprite;
            img.raycastTarget = false;
            img.preserveAspect = false;
            img.type = Image.Type.Simple;
            return img;
        }

        private void ClearChildren(RectTransform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        // ─── Per-frame updates ────────────────────────────────────────

        private void UpdateAllTilePositions()
        {
            var progress = DayProgress;

            // Each tile sits at strip-local x = (i - subDayProgress) * tileWidth.
            // At subDayProgress = 1 it has slid exactly one slot to the left and
            // (after the day rolls) the array index->day mapping shifts by one,
            // so colors at every visible parent-x stay continuous.
            if (pastTiles != null)
                for (var i = 0; i < pastTiles.Length; i++)
                    SetTileX(pastTiles[i], (i - progress) * tileWidth);

            if (futureTiles != null)
                for (var j = 0; j < futureTiles.Length; j++)
                    SetTileX(futureTiles[j], (j - progress) * tileWidth);
        }

        private void SetTileX(Image tile, float x)
        {
            ((RectTransform)tile.transform).anchoredPosition = new Vector2(x, verticalOffset);
        }

        private void UpdateAllTileColors()
        {
            var today = CurrentDayOfYear;

            // Past tile i represents day (today + i - pastDaysVisible).
            //   i = 0                 -> -pastDaysVisible
            //   i = pastDaysVisible   ->  0 (today, hidden behind SeasonHolder)
            if (pastTiles != null)
                for (var i = 0; i < pastTiles.Length; i++)
                {
                    var absDay = Mod(today + i - pastDaysVisible, YearLength);
                    pastTiles[i].color = timeBarUI.GetColorForSeason(GetSeasonForDay(absDay));
                }

            // Future tile j represents day (today + 1 + j).
            //   j = 0                  -> +1
            //   j = futureDaysVisible  -> +(futureDaysVisible+1)   (right excess)
            if (futureTiles != null)
                for (var j = 0; j < futureTiles.Length; j++)
                {
                    var absDay = Mod(today + 1 + j, YearLength);
                    futureTiles[j].color = timeBarUI.GetColorForSeason(GetSeasonForDay(absDay));
                }
        }

        // ─── Season helpers ───────────────────────────────────────────

        // Asks TimeManager which season a given day-of-year falls into, then
        // converts the index to the TimeBarUI.Season enum for color lookup.
        // All the season math lives on TimeManager — this is just a thin cast.
        private TimeBarUI.Season GetSeasonForDay(int dayOfYear)
        {
            var idx = TimeManager.Instance != null
                ? TimeManager.Instance.GetSeasonIndexForDayOfYear(dayOfYear)
                : 0;
            return (TimeBarUI.Season)idx;
        }

        private static int Mod(int x, int m)
        {
            return (x % m + m) % m;
        }
    }
}