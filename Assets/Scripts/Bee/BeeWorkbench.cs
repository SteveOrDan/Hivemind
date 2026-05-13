using UnityEngine;

// Postazione di lavoro semplice usata dalle api durante il gameplay sandbox.
public class BeeWorkbench : MonoBehaviour
{
    private const int MaxWorkers = 2;
    private const int DefaultWorkDurationTicks = 10;

    [SerializeField] private int id;
    [SerializeField] private int defaultWorkDurationTicks = DefaultWorkDurationTicks;

    private readonly Bee[] workerSlots = new Bee[MaxWorkers];
    private readonly int[] remainingWorkTicks = new int[MaxWorkers];

    public int Id => id;

    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
    }

    private void OnDisable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;
    }

    public void SetId(int newId)
    {
        id = newId;
        gameObject.name = $"Workbench_{id}";
    }

    public bool HasFreeSlots()
    {
        CleanupWorkerSlots();

        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == null)
                return true;
        }

        return false;
    }

    public int GetDefaultWorkTime()
    {
        return defaultWorkDurationTicks;
    }

    public bool TryReserveSlot(Bee bee)
    {
        if (bee == null)
            return false;

        CleanupWorkerSlots();

        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == bee)
                return true;
        }

        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == null)
            {
                workerSlots[i] = bee;
                remainingWorkTicks[i] = 0;
                return true;
            }
        }

        return false;
    }

    public bool StartWork(Bee bee, int workTicks)
    {
        if (bee == null)
            return false;

        int clampedTicks = Mathf.Max(1, workTicks);

        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == bee)
            {
                remainingWorkTicks[i] = clampedTicks;
                return true;
            }
        }

        if (!TryReserveSlot(bee))
            return false;

        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == bee)
            {
                remainingWorkTicks[i] = clampedTicks;
                return true;
            }
        }

        return false;
    }

    public void ReleaseSlot(Bee bee)
    {
        if (bee == null)
            return;

        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == bee)
            {
                workerSlots[i] = null;
                remainingWorkTicks[i] = 0;
            }
        }
    }

    public Vector3 GetInteractionWorldPosition(float zValue)
    {
        Vector3 position = transform.position;
        return new Vector3(position.x, position.y, zValue);
    }

    private void HandleTickPassed(int currentTick)
    {
        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == null || remainingWorkTicks[i] <= 0)
                continue;

            remainingWorkTicks[i]--;
        }
    }

    private void CleanupWorkerSlots()
    {
        for (int i = 0; i < workerSlots.Length; i++)
        {
            if (workerSlots[i] == null)
                remainingWorkTicks[i] = 0;
        }
    }
}

