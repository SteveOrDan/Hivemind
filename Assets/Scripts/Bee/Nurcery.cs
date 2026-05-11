using System.Collections.Generic;
using UnityEngine;

// Gestisce la nursery dell'alveare.
// La nursery:
// - puo contenere al massimo 4 larve
// - sa dire se ha ancora posti liberi
// - puo creare una nuova larva quando la regina depone
public class Nurcery : MonoBehaviour
{
    // Numero massimo di larve che la nursery puo contenere contemporaneamente.
    private const int MaxLarvaeCapacity = 4;

    // Identificativo numerico della nursery, utile per distinguerla dalle altre.
    [SerializeField] private int id;

    // Radice opzionale sotto cui creare i GameObject delle larve.
    // Se non assegnata, le larve vengono create come figli della nursery stessa.
    [SerializeField] private Transform larvaSpawnRoot;

    // Prefab opzionale della larva. Se non assegnato, viene creato un GameObject vuoto con componente Larva.
    [SerializeField] private GameObject larvaPrefab;

    // Distanza locale dal centro usata per distribuire le 4 larve all'interno
    // del placeholder quadrato della nursery con una piccola griglia 2x2.
    [SerializeField] private Vector2 larvaSlotOffset = new Vector2(0.2f, 0.2f);

    // Scala applicata alle larve appena spawnate per mantenerle piu piccole della nursery.
    [SerializeField] private Vector3 larvaLocalScale = new Vector3(0.35f, 0.35f, 1f);

    // Lista delle larve attualmente contenute nella nursery.
    private readonly List<Larva> larvae = new List<Larva>(MaxLarvaeCapacity);

    // Restituisce l'id della nursery.
    public int Id => id;

    // Permette al MinistryOfNatality di assegnare l'id al momento dello spawn.
    public void SetId(int newId)
    {
        id = newId;
        gameObject.name = $"Nurcery_{id}";
    }

    // Restituisce true se la nursery ha ancora almeno uno slot libero.
    // Prima del controllo rimuove eventuali riferimenti nulli lasciati da larve distrutte.
    public bool HasFreeSlots()
    {
        CleanupNullLarvaeReferences();
        return larvae.Count < MaxLarvaeCapacity;
    }

    // Prova a creare una nuova larva nella nursery.
    // Ritorna true se la larva e stata creata correttamente.
    public bool TryCreateLarva()
    {
        CleanupNullLarvaeReferences();

        if (!HasFreeSlots())
        {
            Debug.Log($"[Nurcery] {name} (ID: {id}) is full. Cannot create a new larva.");
            return false;
        }

        Transform parentTransform = larvaSpawnRoot != null ? larvaSpawnRoot : transform;
        GameObject larvaObject;
        Larva larvaComponent;

        if (larvaPrefab != null)
        {
            larvaObject = Instantiate(larvaPrefab, parentTransform);
            larvaObject.transform.localPosition = GetLarvaLocalPosition(larvae.Count);
            larvaObject.transform.localRotation = Quaternion.identity;
            larvaObject.transform.localScale = larvaLocalScale;
            larvaComponent = larvaObject.GetComponent<Larva>();

            if (larvaComponent == null)
                larvaComponent = larvaObject.AddComponent<Larva>();
        }
        else
        {
            larvaObject = new GameObject($"Larva_{larvae.Count + 1}");
            larvaObject.transform.SetParent(parentTransform, false);
            larvaObject.transform.localPosition = GetLarvaLocalPosition(larvae.Count);
            larvaObject.transform.localRotation = Quaternion.identity;
            larvaObject.transform.localScale = larvaLocalScale;
            larvaComponent = larvaObject.AddComponent<Larva>();
        }

        EnsureLarvaClickSupport(larvaObject, larvaComponent);
        EnsureLarvaRendersAboveNurcery(larvaObject);
        larvae.Add(larvaComponent);

        Debug.Log($"[Nurcery] {name} (ID: {id}) created a new larva. Current count: {larvae.Count}/{MaxLarvaeCapacity}");
        return true;
    }

    // Elimina dalla lista i riferimenti a larve che non esistono piu.
    private void CleanupNullLarvaeReferences()
    {
        larvae.RemoveAll(larva => larva == null);
    }

    // Restituisce una delle 4 posizioni interne del quadrato della nursery.
    // L'ordine e:
    // 0 = alto-sinistra
    // 1 = alto-destra
    // 2 = basso-sinistra
    // 3 = basso-destra
    private Vector3 GetLarvaLocalPosition(int slotIndex)
    {
        int normalizedIndex = Mathf.Clamp(slotIndex, 0, MaxLarvaeCapacity - 1);
        float offsetX = larvaSlotOffset.x;
        float offsetY = larvaSlotOffset.y;

        switch (normalizedIndex)
        {
            case 0:
                return new Vector3(-offsetX, offsetY, 0f);

            case 1:
                return new Vector3(offsetX, offsetY, 0f);

            case 2:
                return new Vector3(-offsetX, -offsetY, 0f);

            default:
                return new Vector3(offsetX, -offsetY, 0f);
        }
    }

    // Garantisce che la larva spawnata sia cliccabile dal raycast dell'InputManager.
    private void EnsureLarvaClickSupport(GameObject larvaObject, Larva larvaComponent)
    {
        LarvaClickHandler clickHandler = larvaObject.GetComponent<LarvaClickHandler>();
        if (clickHandler == null)
            clickHandler = larvaObject.AddComponent<LarvaClickHandler>();

        if (larvaObject.GetComponent<Collider2D>() == null)
            larvaObject.AddComponent<CircleCollider2D>();
    }

    // Fa in modo che la larva venga resa sopra la nursery, sia come sorting order
    // sia con un piccolo offset sull'asse Z per evitare che finisca dietro allo sprite.
    private void EnsureLarvaRendersAboveNurcery(GameObject larvaObject)
    {
        SpriteRenderer nurcerySpriteRenderer = GetComponent<SpriteRenderer>();
        SpriteRenderer larvaSpriteRenderer = larvaObject.GetComponent<SpriteRenderer>();

        if (larvaSpriteRenderer != null && nurcerySpriteRenderer != null)
        {
            larvaSpriteRenderer.sortingLayerID = nurcerySpriteRenderer.sortingLayerID;
            larvaSpriteRenderer.sortingOrder = nurcerySpriteRenderer.sortingOrder + 1;
        }

        Vector3 localPosition = larvaObject.transform.localPosition;
        larvaObject.transform.localPosition = new Vector3(localPosition.x, localPosition.y, -0.2f);
    }
}
