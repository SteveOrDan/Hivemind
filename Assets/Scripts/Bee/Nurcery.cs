using System.Collections.Generic;
using UnityEngine;

public class Nurcery : MonoBehaviour
{
    private const int MaxLarvaeCapacity = 4;

    [SerializeField] private int id;
    [SerializeField] private Transform larvaSpawnRoot;
    [SerializeField] private GameObject larvaPrefab;
    [SerializeField] private Vector2 larvaSlotOffset = new Vector2(0.2f, 0.2f);
    [SerializeField] private Vector3 larvaLocalScale = new Vector3(0.35f, 0.35f, 1f);

    private readonly List<Larva> larvae = new List<Larva>(MaxLarvaeCapacity);

    public int Id => id;

    public void SetId(int newId)
    {
        id = newId;
        gameObject.name = $"Nurcery_{id}";
    }

    public bool HasFreeSlots()
    {
        CleanupNullLarvaeReferences();
        return larvae.Count < MaxLarvaeCapacity;
    }

    public List<Larva> GetCurrentLarvae()
    {
        CleanupNullLarvaeReferences();
        return new List<Larva>(larvae);
    }

    public bool TryCreateLarva()
    {
        CleanupNullLarvaeReferences();

        if (!HasFreeSlots())
        {
            // Debug.Log($"[Nurcery] {name} (ID: {id}) is full. Cannot create a new larva.");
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

        larvaComponent.SetNurceryOwner(this);
        EnsureLarvaClickSupport(larvaObject);
        EnsureLarvaRendersAboveNurcery(larvaObject);
        larvae.Add(larvaComponent);
        RepositionLarvae();

        Debug.Log("[Nursery] Una larva e stata deposta.");
        return true;
    }

    // Alla schiusa la nursery inoltra la richiesta al ministero,
    // che a sua volta delega al BeeManager la nascita effettiva dell'ape.
    public GameObject RequestBeeSpawnFromLarva(Vector3 worldPosition, BeeSpecies headSpecies, BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
    {
        if (MinistryOfNatality.Instance == null)
        {
            Debug.LogWarning("[Nurcery] Ministero della natalita non trovato. Impossibile completare la schiusa.");
            return null;
        }

        return MinistryOfNatality.Instance.RequestBeeSpawnFromNurcery(
            this,
            worldPosition,
            headSpecies,
            bodySpecies,
            stingerSpecies);
    }

    private void CleanupNullLarvaeReferences()
    {
        int previousCount = larvae.Count;
        larvae.RemoveAll(larva => larva == null);

        if (larvae.Count != previousCount)
            RepositionLarvae();
    }

    private void RepositionLarvae()
    {
        for (int i = 0; i < larvae.Count; i++)
        {
            Larva larva = larvae[i];
            if (larva == null)
                continue;

            larva.transform.localPosition = GetLarvaLocalPosition(i);
            EnsureLarvaRendersAboveNurcery(larva.gameObject);
        }
    }

    private Vector3 GetLarvaLocalPosition(int slotIndex)
    {
        int normalizedIndex = Mathf.Clamp(slotIndex, 0, MaxLarvaeCapacity - 1);
        float offsetX = larvaSlotOffset.x;
        float offsetY = larvaSlotOffset.y;

        switch (normalizedIndex)
        {
            case 0: return new Vector3(-offsetX, offsetY, 0f);
            case 1: return new Vector3(offsetX, offsetY, 0f);
            case 2: return new Vector3(-offsetX, -offsetY, 0f);
            default: return new Vector3(offsetX, -offsetY, 0f);
        }
    }

    private void EnsureLarvaClickSupport(GameObject larvaObject)
    {
        if (larvaObject.GetComponent<LarvaClickHandler>() == null)
            larvaObject.AddComponent<LarvaClickHandler>();

        if (larvaObject.GetComponent<Collider2D>() == null)
            larvaObject.AddComponent<CircleCollider2D>();
    }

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
