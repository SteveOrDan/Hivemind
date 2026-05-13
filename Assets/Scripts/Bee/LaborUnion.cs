using System.Collections.Generic;
using UnityEngine;

// Gestisce centralmente le workbench disponibili nel gameplay sandbox.
public class LaborUnion : MonoBehaviour
{
    private static readonly Vector3 FirstBeeWorkbenchSpawnPosition = new Vector3(-1.4f, 2.2f, 0f);
    private static readonly Vector3 SecondBeeWorkbenchSpawnPosition = new Vector3(2.2f, -1.2f, 0f);

    public static LaborUnion Instance { get; private set; }

    [SerializeField] private GameObject workbenchPrefab;

    private readonly List<BeeWorkbench> workbenches = new List<BeeWorkbench>();
    private int nextBeeWorkbenchId = 1;

    public IReadOnlyList<BeeWorkbench> BeeWorkbenches => workbenches;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        InitializeBeeWorkbenches();
    }

    private void InitializeBeeWorkbenches()
    {
        SpawnBeeWorkbenchAtPosition(FirstBeeWorkbenchSpawnPosition);
        SpawnBeeWorkbenchAtPosition(SecondBeeWorkbenchSpawnPosition);
    }

    public BeeWorkbench SpawnBeeWorkbenchAtPosition(Vector3 worldPosition)
    {
        if (workbenchPrefab == null)
        {
            Debug.LogWarning("[LaborUnion] BeeWorkbench prefab is not assigned. Cannot spawn workbench.");
            return null;
        }

        GameObject workbenchObject = Instantiate(workbenchPrefab, worldPosition, Quaternion.identity);
        BeeWorkbench workbench = workbenchObject.GetComponent<BeeWorkbench>();

        if (workbench == null)
            workbench = workbenchObject.AddComponent<BeeWorkbench>();

        if (workbenchObject.GetComponent<Collider2D>() == null)
            workbenchObject.AddComponent<BoxCollider2D>();

        workbench.SetId(nextBeeWorkbenchId++);
        workbenches.Add(workbench);
        return workbench;
    }
}

