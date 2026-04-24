using System;
using TMPro;
using UnityEngine;

// Elenco dei tipi di risorse globali gestite dal gioco.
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

// Gestisce il conteggio delle risorse, i pagamenti e l'aggiornamento della UI associata.
public class ResourcesManager : MonoBehaviour
{
    // Singleton globale per permettere agli altri sistemi di leggere e modificare le risorse.
    public static ResourcesManager Instance { get; private set; }

    // Quantita iniziali delle risorse, configurabili dall'Inspector.
    [Header("Starting Resources")]
    [SerializeField] private int honey;
    [SerializeField] private int resin;
    [SerializeField] private int water;
    [SerializeField] private int glue;
    [SerializeField] private int pollen;
    [SerializeField] private int nectar;
    [SerializeField] private int food;

    // Riferimenti ai testi TextMeshPro usati per mostrare le risorse nella UI.
    [Header("Resource Texts")]
    [SerializeField] private TextMeshProUGUI honeyText;
    [SerializeField] private TextMeshProUGUI resinText;
    [SerializeField] private TextMeshProUGUI waterText;
    [SerializeField] private TextMeshProUGUI glueText;
    [SerializeField] private TextMeshProUGUI pollenText;
    [SerializeField] private TextMeshProUGUI nectarText;
    [SerializeField] private TextMeshProUGUI foodText;

    // Evento lanciato quando cambia il valore di una specifica risorsa.
    public event Action<GameResource, int> OnResourceChanged;

    // Inizializza il singleton e sincronizza subito la UI con i valori correnti.
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        UpdateResourceTexts();
    }

    // Restituisce la quantita attuale della risorsa richiesta.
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

    // Prova a sottrarre una quantita di risorsa.
    // Restituisce true se il saldo e sufficiente, altrimenti false.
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
        UpdateResourceTexts();
        return true;
    }

    // Aggiunge una quantita positiva alla risorsa richiesta e aggiorna la UI.
    public void Add(GameResource resource, int amount)
    {
        if (amount <= 0)
        {
            Debug.LogWarning("[ResourcesManager] Add called with a non-positive amount.");
            return;
        }

        int currentAmount = GetAmount(resource);
        SetAmount(resource, currentAmount + amount);
        UpdateResourceTexts();
    }

    // Imposta internamente il nuovo valore di una risorsa e notifica i listener.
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

    // Aggiorna tutti i campi TextMeshPro collegati con i valori correnti delle risorse.
    private void UpdateResourceTexts()
    {
        if (honeyText != null)
            honeyText.text = honey.ToString();

        if (resinText != null)
            resinText.text = resin.ToString();

        if (waterText != null)
            waterText.text = water.ToString();

        if (glueText != null)
            glueText.text = glue.ToString();

        if (pollenText != null)
            pollenText.text = pollen.ToString();

        if (nectarText != null)
            nectarText.text = nectar.ToString();

        if (foodText != null)
            foodText.text = food.ToString();
    }
}
