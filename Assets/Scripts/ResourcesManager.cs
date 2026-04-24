using System;
using UnityEngine;

public enum GameResource
{
    Honey,
    Resin,
    Water,
    Glue,
    Pollen,
    Nectar,
    Food
}

public class ResourcesManager : MonoBehaviour
{
    public static ResourcesManager Instance { get; private set; }

    [Header("Starting Resources")]
    [SerializeField] private int honey;
    [SerializeField] private int resin;
    [SerializeField] private int water;
    [SerializeField] private int glue;
    [SerializeField] private int pollen;
    [SerializeField] private int nectar;
    [SerializeField] private int food;

    public event Action<GameResource, int> OnResourceChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public int GetAmount(GameResource resource)
    {
        return resource switch
        {
            GameResource.Honey => honey,
            GameResource.Resin => resin,
            GameResource.Water => water,
            GameResource.Glue => glue,
            GameResource.Pollen => pollen,
            GameResource.Nectar => nectar,
            GameResource.Food => food,
            _ => 0
        };
    }

    public bool Pay(GameResource resource, int amount)
    {
        if (amount <= 0)
        {
            Debug.LogWarning("[ResourcesManager] Pay called with a non-positive amount.");
            return false;
        }

        int currentAmount = GetAmount(resource);
        if (currentAmount < amount)
        {
            return false;
        }

        SetAmount(resource, currentAmount - amount);
        return true;
    }

    public void Add(GameResource resource, int amount)
    {
        if (amount <= 0)
        {
            Debug.LogWarning("[ResourcesManager] Add called with a non-positive amount.");
            return;
        }

        int currentAmount = GetAmount(resource);
        SetAmount(resource, currentAmount + amount);
    }

    private void SetAmount(GameResource resource, int amount)
    {
        switch (resource)
        {
            case GameResource.Honey:
                honey = amount;
                break;
            case GameResource.Resin:
                resin = amount;
                break;
            case GameResource.Water:
                water = amount;
                break;
            case GameResource.Glue:
                glue = amount;
                break;
            case GameResource.Pollen:
                pollen = amount;
                break;
            case GameResource.Nectar:
                nectar = amount;
                break;
            case GameResource.Food:
                food = amount;
                break;
            default:
                Debug.LogWarning($"[ResourcesManager] Unknown resource: {resource}");
                return;
        }

        OnResourceChanged?.Invoke(resource, amount);
    }
}
