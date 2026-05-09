using UnityEngine;
using UnityEngine.UI;

namespace UI.TimeBar
{
    /// <summary>
    /// Two synchronized day-tile strips that flank the SeasonHolder.
    ///
    ///   PAST STRIP    [ -5 | -4 | -3 | -2 | -1 | today* ]   ──┐
    ///                                                          │ today is hidden
    ///   FUTURE STRIP                                  [ +1 | +2 | +3 | +4 | +5 | +6* ]
    ///                                                                              └─ +6 excess
    ///
    /// Both strips slide leftward at exactly one tile-width per game day.
    /// "today" is the past strip's right-edge excess tile, sitting under the
    /// SeasonHolder (which renders on top in the hierarchy). "+6" is the future
    /// strip's right-edge excess tile, riding off the right edge of the bar.
    /// Each tile holds a fixed array index; positions and colors are recomputed
    /// every frame from <c>currentDay</c> + <c>subDayProgress</c>, so day-roll
    /// transitions are visually continuous (the *colour* at every visible x stays
    /// the same across the boundary, only the GameObjects shift).
    /// </summary>
    [DisallowMultipleComponent]
    public class TimeBarTileStrip : MonoBehaviour
    {
        // ─── References ───────────────────────────────────────────────

        [Header("References")]
        [SerializeField] private TimeBarUI timeBarUI;
        [Tooltip("Empty RectTransform under ProgressBarHolder. Tiles for past days will be spawned as its children.")]
        [SerializeField] private RectTransform pastStripContainer;
        [Tooltip("Empty RectTransform under ProgressBarHolder. Tiles for future days will be spawned as its children.")]
        [SerializeField] private RectTransform futureStripContainer;
        [Tooltip("The day-tile sprite (TimeBar_1).")]
        [SerializeField] private Sprite tileSprite;

        // ─── Layout ───────────────────────────────────────────────────

        [Header("Layout (in Unity units — 4× the native pixel size)")]
        [Tooltip("Width of one tile and the spacing between adjacent tiles. Set to 64 if your sprites render at 4× scale.")]
        [SerializeField] private float tileWidth  = 64f;
        [SerializeField] private float tileHeight = 16f;
        [Min(1)] [SerializeField] private int pastDaysVisible   = 5;
        [Min(1)] [SerializeField] private int futureDaysVisible = 5;
        [Tooltip("Vertical offset (Y) of every tile inside its strip container.")]
        [SerializeField] private float verticalOffset = 0f;

        // ─── Time progression ─────────────────────────────────────────

        [Header("Time")]
        [Tooltip("Real seconds per game day at 1× speed. GDD value is 1440 (24 real minutes). Use a low value (e.g. 6) for testing.")]
        [SerializeField] private float secondsPerGameDay = 1440f;
        [Min(1)] [SerializeField] private int daysPerSeason = 60;
        [Tooltip("Day-of-year the game starts on (0 = first day of Spring).")]
        [SerializeField] private int initialDayOfYear = 0;

        private const int SEASONS_PER_YEAR = 4;

        // ─── Internal state ───────────────────────────────────────────

        // Past tiles: index 0 = -pastDaysVisible (leftmost),
        //             index pastDaysVisible = 0 (today, last excess on the right)
        private Image[] pastTiles;

        // Future tiles: index 0 = +1 (leftmost, just right of holder),
        //               index futureDaysVisible = +(futureDaysVisible+1) (right excess)
        private Image[] futureTiles;

        private int   currentDay;
        private float subDayProgress;
        private TimeBarUI.Season lastSeasonPushed = (TimeBarUI.Season)(-1);

        private int YearLength => daysPerSeason * SEASONS_PER_YEAR;

        // ─── Lifecycle ────────────────────────────────────────────────

        private void Start()
        {
            if (!timeBarUI || !pastStripContainer || !futureStripContainer || !tileSprite)
            {
                Debug.LogError("[TimeBarTileStrip] Missing required references.", this);
                enabled = false;
                return;
            }

            currentDay = Mod(initialDayOfYear, YearLength);
            subDayProgress = 0f;

            SpawnTiles();
            UpdateAllTilePositions();
            UpdateAllTileColors();
            PushSeasonToUI(force: true);
        }

        private void Update()
        {
            if (!timeBarUI.IsPlaying) return;

            float advance = (timeBarUI.CurrentSpeed / Mathf.Max(0.0001f, secondsPerGameDay)) * Time.deltaTime;
            subDayProgress += advance;

            bool dayRolled = false;
            while (subDayProgress >= 1f)
            {
                subDayProgress -= 1f;
                currentDay = Mod(currentDay + 1, YearLength);
                dayRolled = true;
            }

            UpdateAllTilePositions();

            if (dayRolled)
            {
                UpdateAllTileColors();
                PushSeasonToUI();
            }
        }

        // ─── Spawning ─────────────────────────────────────────────────

        private void SpawnTiles()
        {
            ClearChildren(pastStripContainer);
            pastTiles = new Image[pastDaysVisible + 1];           // +1 = today excess
            for (int i = 0; i < pastTiles.Length; i++)
                pastTiles[i] = CreateTile($"PastTile_{i}", pastStripContainer);

            ClearChildren(futureStripContainer);
            futureTiles = new Image[futureDaysVisible + 1];       // +1 = +6 buffer excess
            for (int j = 0; j < futureTiles.Length; j++)
                futureTiles[j] = CreateTile($"FutureTile_{j}", futureStripContainer);
        }

        private Image CreateTile(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, worldPositionStays: false);
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot     = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(tileWidth, tileHeight);

            var img = go.GetComponent<Image>();
            img.sprite          = tileSprite;
            img.raycastTarget   = false;
            img.preserveAspect  = false;
            img.type            = Image.Type.Simple;
            return img;
        }

        private void ClearChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else                       DestroyImmediate(child);
            }
        }

        // ─── Per-frame updates ────────────────────────────────────────

        private void UpdateAllTilePositions()
        {
            // Each tile sits at strip-local x = (i - subDayProgress) * tileWidth.
            // At subDayProgress = 1 it has slid exactly one slot to the left and
            // (after the day rolls) the array index→day mapping shifts by one,
            // so colors at every visible parent-x stay continuous.
            if (pastTiles != null)
                for (int i = 0; i < pastTiles.Length; i++)
                    SetTileX(pastTiles[i], (i - subDayProgress) * tileWidth);

            if (futureTiles != null)
                for (int j = 0; j < futureTiles.Length; j++)
                    SetTileX(futureTiles[j], (j - subDayProgress) * tileWidth);
        }

        private void SetTileX(Image tile, float x)
        {
            ((RectTransform)tile.transform).anchoredPosition = new Vector2(x, verticalOffset);
        }

        private void UpdateAllTileColors()
        {
            // Past tile i represents day (currentDay + i - pastDaysVisible).
            //   i = 0                 → -pastDaysVisible
            //   i = pastDaysVisible   →  0 (today, hidden behind SeasonHolder)
            if (pastTiles != null)
            {
                for (int i = 0; i < pastTiles.Length; i++)
                {
                    int absDay = Mod(currentDay + i - pastDaysVisible, YearLength);
                    pastTiles[i].color = timeBarUI.GetColorForSeason(GetSeasonForDay(absDay));
                }
            }

            // Future tile j represents day (currentDay + 1 + j).
            //   j = 0                  → +1
            //   j = futureDaysVisible  → +(futureDaysVisible+1)   (right excess)
            if (futureTiles != null)
            {
                for (int j = 0; j < futureTiles.Length; j++)
                {
                    int absDay = Mod(currentDay + 1 + j, YearLength);
                    futureTiles[j].color = timeBarUI.GetColorForSeason(GetSeasonForDay(absDay));
                }
            }
        }

        // ─── Season helpers ───────────────────────────────────────────

        private TimeBarUI.Season GetSeasonForDay(int absoluteDay)
        {
            int idx = (absoluteDay / daysPerSeason) % SEASONS_PER_YEAR;
            return (TimeBarUI.Season)idx;
        }

        private void PushSeasonToUI(bool force = false)
        {
            var s = GetSeasonForDay(currentDay);
            if (force || s != lastSeasonPushed)
            {
                timeBarUI.SetSeason(s);
                lastSeasonPushed = s;
            }
        }

        private static int Mod(int x, int m) => ((x % m) + m) % m;

        // ─── Public API for debugging / external systems ──────────────

        /// <summary>Skip forward by N game days instantly.</summary>
        public void AdvanceDays(int n)
        {
            if (n <= 0 || pastTiles == null) return;
            currentDay = Mod(currentDay + n, YearLength);
            subDayProgress = 0f;
            UpdateAllTilePositions();
            UpdateAllTileColors();
            PushSeasonToUI();
        }

        public int   CurrentDayOfYear => currentDay;
        public float DayProgress      => subDayProgress;
    }
}