using System.Collections.Generic;
using UnityEngine;

// Gestisce centralmente tutte le nursery presenti nel gioco.
// Responsabilita principali:
// - spawnare le nursery iniziali
// - tenere traccia della lista completa delle nursery attive
// - restituire alla regina la prima nursery con almeno uno slot libero
public class MinistryOfNatality : MonoBehaviour
{
    private static readonly Vector3 FirstNurcerySpawnPosition = new Vector3(-2f, -1.7f, 0f);
    private static readonly Vector3 SecondNurcerySpawnPosition = new Vector3(0.227039993f, 0.491290003f, 0f);

    public static MinistryOfNatality Instance { get; private set; }

    // Prefab usato per istanziare nuove nursery.
    [SerializeField] private GameObject nurceryPrefab;

    // Lista di tutte le nursery attualmente in gioco.
    private readonly List<Nurcery> nurceries = new List<Nurcery>();

    // Contatore incrementale usato per assegnare un id univoco alle nursery create.
    private int nextNurceryId = 1;

    public IReadOnlyList<Nurcery> Nurceries => nurceries;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        InitializeNurceries();
    }

    // Istanzia le due nursery iniziali richieste.
    private void InitializeNurceries()
    {
        SpawnNurceryAtPosition(FirstNurcerySpawnPosition);
        SpawnNurceryAtPosition(SecondNurcerySpawnPosition);
    }

    // Crea una nursery nella posizione richiesta, la registra nella lista e le assegna un id.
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

    // Restituisce la prima nursery con almeno uno slot libero.
    // Se nessuna nursery ha posto, ritorna null.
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
}
