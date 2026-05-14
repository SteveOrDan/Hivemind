using System;
using UnityEngine;

// Gestisce il tempo globale del gioco, i tick e la pausa di gameplay.
public class TimeManager : MonoBehaviour
{
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int TicksPerDay = HoursPerDay * TicksPerGameHour;
    private const float RealSecondsPerGameHour = 60f;

    [SerializeField] private int timeScale = 1;

    private float _timer;

    public static TimeManager Instance { get; private set; }

    public int TotalTicks { get; private set; }

    public int CurrentDay { get; private set; } = 1;

    public int TickOfDay => TotalTicks % TicksPerDay;
    public int CurrentTimeScale => timeScale;
    public bool IsPaused { get; private set; }

    private float BaseRealSecondsPerTick => RealSecondsPerGameHour / TicksPerGameHour;

    private void Awake()
    {
        Instance = this;
        timeScale = Mathf.Max(1, timeScale);
        Time.timeScale = 1f;
        // Debug.Log($"[TimeManager] Awake. TicksPerDay: {TicksPerDay}, TicksPerGameHour: {TicksPerGameHour}, BaseRealSecondsPerTick: {BaseRealSecondsPerTick}, TimeScale: {timeScale}");
    }

    private void Update()
    {
        if (IsPaused)
            return;

        _timer += Time.deltaTime * timeScale;

        while (_timer >= BaseRealSecondsPerTick)
        {
            _timer -= BaseRealSecondsPerTick;
            TotalTicks++;

            if (TotalTicks % TicksPerDay == 0)
                CurrentDay++;

            OnTickPassed?.Invoke(TotalTicks);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Time.timeScale = 1f;
    }

    public event Action<int> OnTickPassed;
    public event Action<int> OnTimeScaleChanged;
    public event Action<bool> OnPauseChanged;

    public void SetTimeScale(int newTimeScale)
    {
        var clampedTimeScale = Mathf.Max(1, newTimeScale);

        if (clampedTimeScale == timeScale)
            return;

        timeScale = clampedTimeScale;
        OnTimeScaleChanged?.Invoke(timeScale);
    }

    public void TogglePause()
    {
        SetPaused(!IsPaused);
    }

    public void SetPaused(bool paused)
    {
        if (IsPaused == paused)
            return;

        IsPaused = paused;
        Time.timeScale = IsPaused ? 0f : 1f;
        OnPauseChanged?.Invoke(IsPaused);
    }
}