using UnityEngine;

public class TimeManager : MonoBehaviour
{
    private const int TicksPerDay = 6;

    public static TimeManager Instance { get; private set; }

    public event System.Action<int> OnTickPassed;

    [SerializeField] private float realSecondsPerTick = 10f;

    private int days = 1;
    private float timer;
    private int totalTicks;

    public int TotalTicks => totalTicks;
    public int CurrentDay => days;
    public int TickOfDay => totalTicks % TicksPerDay;

    private void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        timer += Time.deltaTime;

        while (timer >= realSecondsPerTick)
        {
            timer -= realSecondsPerTick;
            totalTicks++;

            if (totalTicks % TicksPerDay == 0)
            {
                days++;
            }

            OnTickPassed?.Invoke(totalTicks);
        }
    }
}
