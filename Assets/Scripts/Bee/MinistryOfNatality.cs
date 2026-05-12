using System.Collections.Generic;
using UnityEngine;

// Gestisce centralmente nursery, larve e nascita di nuove api.
public class MinistryOfNatality : MonoBehaviour
{
    private static readonly Vector3 FirstNurcerySpawnPosition = new Vector3(-2f, -1.7f, 0f);
    private static readonly Vector3 SecondNurcerySpawnPosition = new Vector3(0.227039993f, 0.491290003f, 0f);

    public static MinistryOfNatality Instance { get; private set; }

    [SerializeField] private GameObject nurceryPrefab;

    // Spawner usato per creare nuove api quando una larva completa la schiusa.
    [SerializeField] private Bees.BeePlaceholderSpawner beePlaceholderSpawner;

    private readonly List<Nurcery> nurceries = new List<Nurcery>();
    private int nextNurceryId = 1;

    public IReadOnlyList<Nurcery> Nurceries => nurceries;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (beePlaceholderSpawner == null)
            beePlaceholderSpawner = FindAnyObjectByType<Bees.BeePlaceholderSpawner>();

        InitializeNurceries();
    }

    private void InitializeNurceries()
    {
        SpawnNurceryAtPosition(FirstNurcerySpawnPosition);
        SpawnNurceryAtPosition(SecondNurcerySpawnPosition);
    }

    public Nurcery SpawnNurceryAtPosition(Vector3 worldPosition)
    {
        if (nurceryPrefab == null)
        {
            Debug.LogWarning("[MinistryOfNatality] Nurcery prefab is not assigned. Cannot spawn nursery.");
            return null;
        }

        GameObject nurceryObject = Instantiate(nurceryPrefab, worldPosition, Quaternion.identity);
        Nurcery nurcery = nurceryObject.GetComponent<Nurcery>();

        if (nurcery == null)
            nurcery = nurceryObject.AddComponent<Nurcery>();

        nurcery.SetId(nextNurceryId++);
        nurceries.Add(nurcery);

        Debug.Log($"[MinistryOfNatality] Spawned {nurcery.name} at {worldPosition}.");
        return nurcery;
    }

    public Nurcery GetFirstAvailableNurcery()
    {
        for (int i = 0; i < nurceries.Count; i++)
        {
            if (nurceries[i] == null)
                continue;

            if (nurceries[i].HasFreeSlots())
                return nurceries[i];
        }

        return null;
    }

    // Raccoglie tutte le larve attualmente presenti in tutte le nursery valide.
    public List<Larva> GetAllCurrentLarvae()
    {
        List<Larva> allLarvae = new List<Larva>();

        for (int i = 0; i < nurceries.Count; i++)
        {
            if (nurceries[i] == null)
                continue;

            allLarvae.AddRange(nurceries[i].GetCurrentLarvae());
        }

        return allLarvae;
    }

    // Restituisce una larva casuale tra tutte quelle attualmente deposte nelle nursery.
    public Larva GetRandomLarvaToFertilize()
    {
        List<Larva> allLarvae = GetAllCurrentLarvae();
        if (allLarvae.Count == 0)
            return null;

        int randomIndex = Random.Range(0, allLarvae.Count);
        return allLarvae[randomIndex];
    }

    // Quando una larva completa la schiusa, il ministero crea una nuova ape
    // nella stessa posizione con le tre specie scelte dal DNA della larva.
    public GameObject SpawnBeeFromLarva(Vector3 worldPosition, BeeSpecies headSpecies, BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
    {
        if (beePlaceholderSpawner == null)
            beePlaceholderSpawner = FindAnyObjectByType<Bees.BeePlaceholderSpawner>();

        if (beePlaceholderSpawner == null)
        {
            Debug.LogWarning("[MinistryOfNatality] BeePlaceholderSpawner not found. Cannot spawn bee from larva.");
            return null;
        }

        return beePlaceholderSpawner.SpawnBeeAt(worldPosition, headSpecies, bodySpecies, stingerSpecies);
    }
}
