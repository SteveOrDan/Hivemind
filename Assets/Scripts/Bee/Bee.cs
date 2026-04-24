using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;



public class Bee : MonoBehaviour
{
    private const int TicksPerDay = 6;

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
    private int amountToEat;

    private BeeSpecies[] species;

    private int tickLife;
    private int lastMealTick;
    private int ticksBetweenMeals;


    public void Initialize(BeeSpecies head, BeeSpecies body, BeeSpecies stinger)
    {
        species = new BeeSpecies[] { head, body, stinger };


        GenerateRandomStats();
        Debug.Log(ToString());
        ApplySpeciesModifiers();

        tickLife = CalculateLifeTicks();
        Debug.Log(ToString());

        ticksBetweenMeals = CalculateTicksBetweenMeals();
        lastMealTick = TimeManager.Instance != null ? TimeManager.Instance.TotalTicks : 0;

    }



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

    private JObject FindRaceData(JArray races, string raceName)
    {
        foreach (JObject race in races)
        {
            if ((string)race["name"] == raceName)
                return race;
        }

        return null;
    }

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
            "}";
    }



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




    private void OnEnable()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
        }
    }

    private void OnDisable()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;
        }
    }

    private void HandleTickPassed(int currentTick)
    {
        tickLife--;

        if (tickLife <= 0)
            Die();
        else
        {
            if (currentTick - lastMealTick >= ticksBetweenMeals)
                Eat();


        }
    }


    private void Eat()
    {
        if (ResourcesManager.Pay(GameResource.Food, amountToEat))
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




    private int CalculateTicksBetweenMeals()
    {
        if (hunger >= 5f)
        {
            float t = Mathf.InverseLerp(5f, 7.5f, hunger);
            return Mathf.RoundToInt(Mathf.Lerp(6f, 12f, t));
        }

        float lowT = Mathf.InverseLerp(3f, 5f, hunger);
        return Mathf.RoundToInt(Mathf.Lerp(3f, 6f, lowT));
    }

    private int CalculateLifeTicks()
    {
        float t = Mathf.InverseLerp(2.5f, 8.5f, lifeSpan);
        float daysToLive = Mathf.Lerp(15f, 35f, t);
        return Mathf.RoundToInt(daysToLive * TicksPerDay);
    }

    private void Die()
    {
        Destroy(gameObject);
    }


}

