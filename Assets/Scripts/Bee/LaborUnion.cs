using System.Collections.Generic;
using UnityEngine;

// Gestisce centralmente le workbench disponibili nel gameplay sandbox.
public class LaborUnion : MonoBehaviour
{
    private static readonly Vector3 FirstWorkbenchSpawnPosition = new Vector3(-1.4f, 2.2f, 0f);
    private static readonly Vector3 SecondWorkbenchSpawnPosition = new Vector3(2.2f, -1.2f, 0f);

    public static LaborUnion Instance { get; private set; }

    [SerializeField] private GameObject workbenchPrefab;

    private readonly List<Workbench> workbenches = new List<Workbench>();
    private int nextWorkbenchId = 1;

    public IReadOnlyList<Workbench> Workbenches => workbenches;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        InitializeWorkbenches();
    }

    private void InitializeWorkbenches()
    {
        SpawnWorkbenchAtPosition(FirstWorkbenchSpawnPosition);
        SpawnWorkbenchAtPosition(SecondWorkbenchSpawnPosition);
    }

    public Workbench SpawnWorkbenchAtPosition(Vector3 worldPosition)
    {
        if (workbenchPrefab == null)
        {
            Debug.LogWarning("[LaborUnion] Workbench prefab is not assigned. Cannot spawn workbench.");
            return null;
        }

        GameObject workbenchObject = Instantiate(workbenchPrefab, worldPosition, Quaternion.identity);
        Workbench workbench = workbenchObject.GetComponent<Workbench>();

        if (workbench == null)
            workbench = workbenchObject.AddComponent<Workbench>();

        if (workbenchObject.GetComponent<Collider2D>() == null)
            workbenchObject.AddComponent<BoxCollider2D>();

        workbench.SetId(nextWorkbenchId++);
        workbenches.Add(workbench);
        return workbench;
    }
}
