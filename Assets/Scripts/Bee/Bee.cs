using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;

// Gestisce stats, bisogni e ciclo di vita di una singola ape.
public class Bee : MonoBehaviour
{
    // Numero di tick che compongono una giornata completa in-game.
    private const int TicksPerDay = 24;

    // Stat base/genetiche dell'ape.
    private float lifeSpan;
    private float hunger;
    private float movementSpeed;
    private float size;
    private float energy;
    private float resourceGathering;
    private float workSpeed;
    private float agression;
    private float sweetness;
    private float luck;

    // Quantita di cibo consumata ad ogni pasto.
    private int amountToEat;

    // Specie che compongono testa, corpo e pungiglione dell'ape.
    private BeeSpecies[] species;

    // Tick di vita rimanenti prima della morte.
    private int tickLife;

    // Tick dell'ultimo pasto effettuato.
    private int lastMealTick;

    // Intervallo in tick tra un pasto e il successivo.
    private int ticksBetweenMeals;

    // Tick dell'ultimo risveglio.
    private int lastWakeTick;

    // Durata della fase di veglia prima del sonno successivo.
    private int awakeDurationTicks;

    // Numero di tick che l'ape deve dormire in un ciclo completo.
    private int sleepDurationTicks;

    // Tick di sonno ancora da completare nel blocco di riposo attuale.
    private int sleepTicksRemaining;

    // True se l'ape si trova attualmente nello stato di sonno.
    private bool isSleeping;

    // Inizializza l'ape con le tre specie che la compongono e calcola tutti i valori runtime derivati.
    public void Initialize(BeeSpecies head, BeeSpecies body, BeeSpecies stinger)
    {
        species = new BeeSpecies[] { head, body, stinger };

        GenerateRandomStats();
        Debug.Log(ToString());
        ApplySpeciesModifiers();

        tickLife = CalculateLifeTicks();
        ticksBetweenMeals = CalculateTicksBetweenMeals();
        sleepDurationTicks = CalculateSleepDurationTicks();
        awakeDurationTicks = TicksPerDay - sleepDurationTicks;

        int currentTick = TimeManager.Instance != null ? TimeManager.Instance.TotalTicks : 0;
        lastMealTick = currentTick;
        lastWakeTick = currentTick;
        sleepTicksRemaining = 0;
        isSleeping = false;

        Debug.Log(ToString());
    }

    // Genera le stat casuali di partenza prima dell'applicazione dei modificatori razziali.
    private void GenerateRandomStats()
    {
        lifeSpan = Random.Range(2.5f, 8.5f);
        hunger = Random.Range(3f, 7.5f);
        movementSpeed = Random.Range(3.75f, 8f);
        size = Random.Range(3.5f, 6.5f);
        energy = Random.Range(3.75f, 6.25f);
        resourceGathering = Random.Range(2.5f, 7f);
        workSpeed = Random.Range(4f, 7f);
        agression = Random.Range(3f, 7f);
        sweetness = Random.Range(2f, 7f);
        luck = Random.Range(0f, 10f);
    }

    // Legge il JSON una sola volta e applica:
    // 1) i modificatori di stats delle specie
    // 2) il calcolo della quantita di cibo da mangiare
    private void ApplySpeciesModifiers()
    {
        string path = Path.Combine(Application.streamingAssetsPath, "BeeModifiers.json");

        if (!File.Exists(path))
        {
            Debug.LogError("BeeModifiers.json non trovato in: " + path);
            return;
        }

        string json = File.ReadAllText(path);
        JObject root = JObject.Parse(json);
        JArray races = (JArray)root["races"];

        HashSet<string> lockedStats = new HashSet<string>();
        HashSet<BeeSpecies> uniqueSpecies = new HashSet<BeeSpecies>(species);
        float totalAmountToEat = 0f;
        int validSpeciesCount = 0;

        foreach (BeeSpecies currentSpecies in uniqueSpecies)
        {
            string raceName = currentSpecies.ToString();
            JObject raceData = FindRaceData(races, raceName);

            if (raceData == null)
            {
                Debug.LogWarning("Razza non trovata nel JSON: " + raceName);
                continue;
            }

            JToken amountToken = raceData["AmountToEat"];
            if (amountToken != null)
            {
                totalAmountToEat += amountToken.Value<float>();
                validSpeciesCount++;
            }
            else
            {
                Debug.LogWarning("AmountToEat non trovato nel JSON per: " + raceName);
            }

            if (currentSpecies == BeeSpecies.HoneyBee)
                continue;

            ApplyStatModifier(raceData, "Life Span", ref lifeSpan, lockedStats);
            ApplyStatModifier(raceData, "Hunger", ref hunger, lockedStats);
            ApplyStatModifier(raceData, "Speed", ref movementSpeed, lockedStats);
            ApplyStatModifier(raceData, "Size", ref size, lockedStats);
            ApplyStatModifier(raceData, "Energy", ref energy, lockedStats);
            ApplyStatModifier(raceData, "Resource Gathering", ref resourceGathering, lockedStats);
            ApplyStatModifier(raceData, "Work Speed", ref workSpeed, lockedStats);
            ApplyStatModifier(raceData, "Agression", ref agression, lockedStats);
            ApplyStatModifier(raceData, "Sweetness", ref sweetness, lockedStats);
            ApplyStatModifier(raceData, "Luck", ref luck, lockedStats);
        }

        amountToEat = validSpeciesCount > 0
            ? Mathf.RoundToInt(totalAmountToEat / validSpeciesCount)
            : 0;
    }

    // Cerca e restituisce il blocco JSON relativo a una specifica specie.
    private JObject FindRaceData(JArray races, string raceName)
    {
        foreach (JObject race in races)
        {
            if ((string)race["name"] == raceName)
                return race;
        }

        return null;
    }

    // Applica un singolo modificatore di stat preso dal JSON.
    // Alcune stats possono essere "bloccate" se una specie usa l'operazione set.
    private void ApplyStatModifier(JObject raceData, string statName, ref float statValue, HashSet<string> lockedStats)
    {
        if (lockedStats.Contains(statName))
            return;

        JObject statData = raceData[statName] as JObject;
        if (statData == null)
            return;

        string operation = (string)statData["operation"];
        JToken modifierToken = statData["modifier"];

        if (operation == "default" || modifierToken == null)
            return;

        if (modifierToken.Type == JTokenType.String && modifierToken.ToString() == "default")
            return;

        float modifier = modifierToken.Value<float>();

        switch (operation)
        {
            case "sum":
                statValue += modifier;
                break;

            case "multiplay":
                statValue *= modifier;
                break;

            case "set":
                statValue = modifier;
                lockedStats.Add(statName);
                break;
        }
    }

    // Rappresentazione testuale dell'ape utile per debug in console.
    public override string ToString()
    {
        string speciesText = species == null || species.Length == 0
            ? "None"
            : string.Join(", ", species);

        return
            "Bee\n" +
            "{\n" +
            $"  Species: {speciesText}\n" +
            $"  LifeSpan: {lifeSpan:F2}\n" +
            $"  Hunger: {hunger:F2}\n" +
            $"  MovementSpeed: {movementSpeed:F2}\n" +
            $"  Size: {size:F2}\n" +
            $"  Energy: {energy:F2}\n" +
            $"  ResourceGathering: {resourceGathering:F2}\n" +
            $"  WorkSpeed: {workSpeed:F2}\n" +
            $"  Agression: {agression:F2}\n" +
            $"  Sweetness: {sweetness:F2}\n" +
            $"  Luck: {luck:F2}\n" +
            $"  AmountToEat: {amountToEat}\n" +
            $"  TickLife: {tickLife}\n" +
            $"  SleepDurationTicks: {sleepDurationTicks}\n" +
            $"  IsSleeping: {isSleeping}\n" +
            "}";
    }

    // Restituisce una stat in base al nome testuale richiesto.
    public float GetStat(string statName)
    {
        switch (statName)
        {
            case "LifeSpan":
                return lifeSpan;

            case "Hunger":
                return hunger;

            case "Speed":
                return movementSpeed;

            case "Size":
                return size;

            case "Energy":
                return energy;

            case "ResourceGathering":
                return resourceGathering;

            case "WorkSpeed":
                return workSpeed;

            case "Agression":
                return agression;

            case "Sweetness":
                return sweetness;

            case "Luck":
                return luck;

            default:
                Debug.LogWarning("Stat non trovata: " + statName);
                return 0f;
        }
    }

    // Sottoscrive l'ape ai tick globali del TimeManager quando l'oggetto viene attivato.
    private void OnEnable()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
        }
    }

    // Rimuove la sottoscrizione ai tick per evitare callback su oggetti disattivati/distrutti.
    private void OnDisable()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;
        }
    }

    // Gestisce tutto il ciclo per tick dell'ape.
    // Priorita: morte > fame > sonno.
    private void HandleTickPassed(int currentTick)
    {
        // Ogni tick l'ape consuma un tick di vita.
        tickLife--;

        // Se la vita termina, la morte ha priorita assoluta.
        if (tickLife <= 0)
        {
            Die();
            return;
        }

        // Se l'ape sta dormendo continua il sonno, ma puo comunque morire per vecchiaia
        // perche il controllo della vita avviene all'inizio della funzione.
        if (isSleeping)
        {
            sleepTicksRemaining--;

            // Quando finisce il sonno, salva il tick del risveglio e torna attiva.
            if (sleepTicksRemaining <= 0)
            {
                isSleeping = false;
                lastWakeTick = currentTick;
                Debug.Log("Mi sono svegliata !!!");
            }
            else
            {
                Debug.Log("Sto dormendo ancora per "+sleepTicksRemaining+" tick");
                return;
            }
        }

        // Controlla se, in base al tempo passato dal risveglio, l'ape dovrebbe gia stare dormendo.
        bool shouldBeSleeping = currentTick - lastWakeTick >= awakeDurationTicks;

        // Se e ora di mangiare, la fame ha priorita sul sonno.
        if (currentTick - lastMealTick >= ticksBetweenMeals)
        {
            Eat();

            // Se l'ape resta sveglia per mangiare quando invece dovrebbe dormire,
            // subisce una penalita di sonno.
            if (shouldBeSleeping)
            {
                ApplySleepPenalty();
            }

            return;
        }

        // Solo se non deve mangiare puo entrare nello stato di sonno.
        if (shouldBeSleeping)
        {
            StartSleeping();
            Debug.Log("Ho iniziato a dormire");
        }
    }

    // Prova a far mangiare l'ape consumando Food dal ResourcesManager.
    // Se il cibo manca, la stat hunger peggiora.
    private void Eat()
    {
        if (ResourcesManager.Instance.Pay(GameResource.Food, amountToEat))
        {
            if (TimeManager.Instance != null)
                lastMealTick = TimeManager.Instance.TotalTicks;
            else
                Debug.Log("TimeManager is NULL !!!");
        }
        else
        {
            hunger = Mathf.Max(3f, hunger - 0.1f);
            ticksBetweenMeals = CalculateTicksBetweenMeals();
        }
    }

    // Converte la stat Hunger in tick tra un pasto e il successivo.
    // Hunger piu alta = meno pasti.
    private int CalculateTicksBetweenMeals()
    {
        if (hunger >= 5f)
        {
            float t = Mathf.InverseLerp(5f, 7.5f, hunger);
            return Mathf.RoundToInt(Mathf.Lerp(24f, 48f, t));
        }

        float lowT = Mathf.InverseLerp(3f, 5f, hunger);
        return Mathf.RoundToInt(Mathf.Lerp(12f, 24f, lowT));
    }

    // Converte la stat Energy in tick di sonno per ciclo giornaliero.
    // Energy piu alta = piu ore di sonno richieste.
    private int CalculateSleepDurationTicks()
    {
        float t = Mathf.InverseLerp(3.75f, 6.25f, energy);
        return Mathf.RoundToInt(Mathf.Lerp(5f, 12f, t));
    }

    // Converte la stat LifeSpan in tick di vita totali.
    private int CalculateLifeTicks()
    {
        float t = Mathf.InverseLerp(2.5f, 8.5f, lifeSpan);
        float daysToLive = Mathf.Lerp(15f, 35f, t);
        return Mathf.RoundToInt(daysToLive * TicksPerDay);
    }

    // Fa entrare l'ape nello stato di sonno inizializzando il contatore dei tick da dormire.
    private void StartSleeping()
    {
        isSleeping = true;
        sleepTicksRemaining = sleepDurationTicks;
    }

    // Penalita applicata quando l'ape resta sveglia oltre il dovuto.
    // Aumentando Energy aumenta anche il sonno richiesto nel ciclo successivo.
    private void ApplySleepPenalty()
    {
        energy = Mathf.Min(6.25f, energy + 0.1f);
        sleepDurationTicks = CalculateSleepDurationTicks();
        awakeDurationTicks = TicksPerDay - sleepDurationTicks;
    }

    // Elimina il GameObject dell'ape quando la sua vita termina.
    private void Die()
    {
        Destroy(gameObject);
    }
}
