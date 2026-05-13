using UnityEngine;

// Gestisce il tempo globale del gioco, i tick e la pausa di gameplay.
public class TimeManager : MonoBehaviour
{
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int TicksPerDay = HoursPerDay * TicksPerGameHour;
    private const float RealSecondsPerGameHour = 60f;

    public static TimeManager Instance { get; private set; }

    public event System.Action<int> OnTickPassed;
    public event System.Action<int> OnTimeScaleChanged;
    public event System.Action<bool> OnPauseChanged;

    [SerializeField] private int timeScale = 1;

    private int days = 1;
    private float timer;
    private int totalTicks;
    private bool isPaused;

    public int TotalTicks => totalTicks;
    public int CurrentDay => days;
    public int TickOfDay => totalTicks % TicksPerDay;
    public int CurrentTimeScale => timeScale;
    public bool IsPaused => isPaused;

    private float BaseRealSecondsPerTick => RealSecondsPerGameHour / TicksPerGameHour;

    private void Awake()
    {
        Instance = this;
        timeScale = Mathf.Max(1, timeScale);
        UnityEngine.Time.timeScale = 1f;
        // Debug.Log($"[TimeManager] Awake. TicksPerDay: {TicksPerDay}, TicksPerGameHour: {TicksPerGameHour}, BaseRealSecondsPerTick: {BaseRealSecondsPerTick}, TimeScale: {timeScale}");
    }

    private void Update()
    {
        if (isPaused)
            return;

        timer += UnityEngine.Time.deltaTime * timeScale;

        while (timer >= BaseRealSecondsPerTick)
        {
            timer -= BaseRealSecondsPerTick;
            totalTicks++;

            if (totalTicks % TicksPerDay == 0)
                days++;

            OnTickPassed?.Invoke(totalTicks);
        }
    }

    public void SetTimeScale(int newTimeScale)
    {
        int clampedTimeScale = Mathf.Max(1, newTimeScale);

        if (clampedTimeScale == timeScale)
            return;

        timeScale = clampedTimeScale;
        OnTimeScaleChanged?.Invoke(timeScale);
    }

    public void TogglePause()
    {
        SetPaused(!isPaused);
    }

    public void SetPaused(bool paused)
    {
        if (isPaused == paused)
            return;

        isPaused = paused;
        UnityEngine.Time.timeScale = isPaused ? 0f : 1f;
        OnPauseChanged?.Invoke(isPaused);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            UnityEngine.Time.timeScale = 1f;
    }
}
