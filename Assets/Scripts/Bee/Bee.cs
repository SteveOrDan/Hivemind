using UnityEngine;
using System.Collections.Generic;
using Bees;
using EditSystem.WorkbenchEditMode;

// Gestisce stats, bisogni, ciclo di vita e azioni di una singola ape.
public class Bee : MonoBehaviour
{
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int TicksPerDay = HoursPerDay * TicksPerGameHour;
    private const float ActionDestinationTolerance = 0.1f;
    private const int LegacyTickMultiplier = TicksPerGameHour;

    [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;
    [SerializeField] private SpriteRenderer beeSpriteRenderer;
    [SerializeField] private Color sleepingColor = Color.black;
    [SerializeField] private Color fertilizingLarvaColor = new Color(1f, 0.5f, 0.05f, 1f);
    [SerializeField] private Color fertilizingLarvaGlowColor = new Color(1f, 0.75f, 0.2f, 1f);
    [SerializeField] private Color workingAtBenchColor = new Color(0.3f, 0.85f, 0.35f, 1f);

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
    private List<BeeAction> pendingActions = new List<BeeAction>();
    private int actionProgress;
    private BeeAction currentAction;
    private int tickLife;
    private int lastMealTick;
    private int ticksBetweenMeals;
    private int lastWakeTick;
    private int awakeDurationTicks;
    private int sleepDurationTicks;
    private int sleepTicksRemaining;
    private bool isSleeping;
    private bool selected;
    private Color awakeColor;
    private BeeAgent beeAgent;
    private bool hasAppliedMovementAction;
    private ActionType lastAppliedMovementActionType;
    private Vector3 lastAppliedMovementDestination;
    private bool lastAppliedMovementHadDestination;
    private bool movementSyncPending;
    private float movementPlaneZ;
    private int defaultSortingOrder;

    // Cooldown che limita la fertilizzazione a una sola volta al giorno in-game.
    private int larvaFertilizationCooldownTicks;

    // Riferimento alla larva che questa ape sta raggiungendo/fecondando.
    private Larva assignedLarva;

    // Workbench reale riservata per la prossima/attuale azione di lavoro dell'ape.
    private Workbench assignedBeeWorkbench;

    // True mentre l'ape sta lavorando ferma sulla workbench assegnata.
    private bool isWorkingAtBench;
    private bool hasLoggedWorkbenchArrival;

    // True mentre l'ape sta fisicamente andando verso la larva scelta dal ministero.
    private bool isGoingToLarvaToFertilize;

    // True durante il breve stato di fecondazione, dopo l'arrivo sulla larva.
    private bool isFertilizingLarva;

    // Durata residua del breve stato visivo/di gameplay in cui l'ape e viola.
    private int larvaFertilizationTicksRemaining;

    private void Awake()
    {
        beeAgent = GetComponent<BeeAgent>();
        movementPlaneZ = transform.position.z;

        if (beeSpriteRenderer == null)
            beeSpriteRenderer = GetComponent<SpriteRenderer>();

        if (beeSpriteRenderer != null)
        {
            awakeColor = beeSpriteRenderer.color;
            defaultSortingOrder = beeSpriteRenderer.sortingOrder;
        }
    }

    public void Initialize(BeeSpecies head, BeeSpecies body, BeeSpecies stinger)
    {
        species = new BeeSpecies[] { head, body, stinger };

        GenerateRandomStats();
        // Debug.Log(ToString());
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
        selected = false;
        actionProgress = 0;
        currentAction = null;
        pendingActions.Clear();
        larvaFertilizationCooldownTicks = 0;
        assignedLarva = null;
        isGoingToLarvaToFertilize = false;
        isFertilizingLarva = false;
        larvaFertilizationTicksRemaining = 0;
        EnsureFallbackWanderingAction();
        hasAppliedMovementAction = false;
        movementSyncPending = true;
        SyncMovementWithCurrentAction();

        // Debug.Log(ToString());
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
        if (speciesRegistry == null)
        {
            Debug.LogError("BeeSpeciesRegistryScrObj non assegnato alla Bee.");
            return;
        }

        HashSet<string> lockedStats = new HashSet<string>();
        HashSet<BeeSpecies> uniqueSpecies = new HashSet<BeeSpecies>(species);
        float totalAmountToEat = 0f;
        int validSpeciesCount = 0;

        speciesRegistry.Init();

        foreach (BeeSpecies currentSpecies in uniqueSpecies)
        {
            BeeSpeciesDefinitionScrObj speciesDefinition = speciesRegistry.Get(currentSpecies);

            if (speciesDefinition == null)
            {
                Debug.LogWarning("Definizione specie non trovata nel registry: " + currentSpecies);
                continue;
            }

            totalAmountToEat += speciesDefinition.amountToEat;
            validSpeciesCount++;

            if (currentSpecies == BeeSpecies.HoneyBee)
                continue;

            ApplyStatModifier(speciesDefinition.lifeSpan, "LifeSpan", ref lifeSpan, lockedStats);
            ApplyStatModifier(speciesDefinition.hunger, "Hunger", ref hunger, lockedStats);
            ApplyStatModifier(speciesDefinition.speed, "Speed", ref movementSpeed, lockedStats);
            ApplyStatModifier(speciesDefinition.size, "Size", ref size, lockedStats);
            ApplyStatModifier(speciesDefinition.energy, "Energy", ref energy, lockedStats);
            ApplyStatModifier(speciesDefinition.resourceGathering, "ResourceGathering", ref resourceGathering, lockedStats);
            ApplyStatModifier(speciesDefinition.workSpeed, "WorkSpeed", ref workSpeed, lockedStats);
            ApplyStatModifier(speciesDefinition.agression, "Agression", ref agression, lockedStats);
            ApplyStatModifier(speciesDefinition.sweetness, "Sweetness", ref sweetness, lockedStats);
            ApplyStatModifier(speciesDefinition.luck, "Luck", ref luck, lockedStats);
        }

        amountToEat = validSpeciesCount > 0
            ? Mathf.RoundToInt(totalAmountToEat / validSpeciesCount)
            : 0;
    }

    private void ApplyStatModifier(BeeSpeciesStatModifier statModifier, string statName, ref float statValue, HashSet<string> lockedStats)
    {
        if (lockedStats.Contains(statName))
            return;

        if (statModifier.operation == BeeSpeciesModifierOperation.Default)
            return;

        switch (statModifier.operation)
        {
            case BeeSpeciesModifierOperation.Sum:
                statValue += statModifier.modifier;
                break;
            case BeeSpeciesModifierOperation.Multiply:
                statValue *= statModifier.modifier;
                break;
            case BeeSpeciesModifierOperation.Set:
                statValue = statModifier.modifier;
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
            $"  Selected: {selected}\n" +
            $"  LarvaFertilizationCooldownTicks: {larvaFertilizationCooldownTicks}\n" +
            $"  AssignedLarva: {(assignedLarva != null ? assignedLarva.name : "None")}\n" +
            $"  AssignedWorkbench: {(assignedBeeWorkbench != null ? assignedBeeWorkbench.name : "None")}\n" +
            $"  IsGoingToLarvaToFertilize: {isGoingToLarvaToFertilize}\n" +
            $"  IsFertilizingLarva: {isFertilizingLarva}\n" +
            $"  SleepStatus: {GetSleepStatusText()}\n" +
            $"  CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}\n" +
            $"  PendingActionsCount: {pendingActions.Count}";
    }

    public bool IsSelected() => selected;
    public int GetAmountToEat() => amountToEat;
    public int GetTicksBetweenMeals() => ticksBetweenMeals;

    public BeeSpecies[] GetSpeciesGenes()
    {
        return species != null ? (BeeSpecies[])species.Clone() : new BeeSpecies[0];
    }

    // Restituisce solo le specie uniche possedute dall'ape.
    // Se la genetica e HoneyBee, HoneyBee, HoneyBee restituisce solo HoneyBee una volta.
    public List<BeeSpecies> GetDistinctSpeciesGenes()
    {
        List<BeeSpecies> distinctGenes = new List<BeeSpecies>();
        if (species == null)
            return distinctGenes;

        HashSet<BeeSpecies> uniqueSpecies = new HashSet<BeeSpecies>(species);
        distinctGenes.AddRange(uniqueSpecies);
        return distinctGenes;
    }

    public float GetDailyFoodConsumption()
    {
        if (ticksBetweenMeals <= 0)
            return 0f;

        return amountToEat * ((float)TicksPerDay / ticksBetweenMeals);
    }

    // Mette in coda un'azione di lavoro verso la workbench selezionata,
    // senza interrompere l'azione che l'ape sta gia svolgendo.
    public bool TryQueueWorkbenchAction(Workbench workbench)
    {
        if (workbench == null)
        {
            Debug.LogWarning("[Ape] Nessuna workbench valida selezionata.");
            return false;
        }
        /*
        if (HasQueuedOrActiveWorkbenchAction())
        {
            Debug.Log("[Ape] Questa ape ha gia un'azione di lavoro assegnata o in corso.");
            return false;
        }
        */
        if (!workbench.TryReserveSlot(this))
        {
            Debug.Log("[Ape] La workbench selezionata non ha posti liberi.");
            return false;
        }

        assignedBeeWorkbench = workbench;
        hasLoggedWorkbenchArrival = false;
        pendingActions.Add(new BeeAction(
            ActionType.WorkingAtBench,
            workbench.GetInteractionWorldPosition(transform.position.z),
            workbench.GetDefaultWorkTime()
        ));

        Debug.Log("[Ape] Un'ape ha messo in coda un lavoro alla workbench.");

        if (selected)
            RefreshSelectedBeeInfoPanel();

        return true;
    }

    public bool UpdateBeeAgendaInPause(BeeAction newAction)
    {
        if (newAction == null)
            return false;

        pendingActions.Add(newAction);

        if (selected)
            RefreshSelectedBeeInfoPanel();

        return true;
    }

    public bool UpdateBeeAgendaInPause(Workbench workbench)
    {
        return TryQueueWorkbenchAction(workbench);
    }

    public void SetSelected(bool isSelected)
    {
        selected = isSelected;

        if (selected)
        {
            EnsureFallbackWanderingAction();
            RefreshSelectedBeeInfoPanel();
        }
    }

    public float GetStat(string statName)
    {
        switch (statName)
        {
            case "LifeSpan": return lifeSpan;
            case "Hunger": return hunger;
            case "Speed": return movementSpeed;
            case "Size": return size;
            case "Energy": return energy;
            case "ResourceGathering": return resourceGathering;
            case "WorkSpeed": return workSpeed;
            case "Agression": return agression;
            case "Sweetness": return sweetness;
            case "Luck": return luck;
            default:
                Debug.LogWarning("Stat non trovata: " + statName);
                return 0f;
        }
    }

    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
    }

    private void OnDisable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;

        if (selected)
            BeeClickHandler.ClearSelection();

        ReleaseAssignedWorkbenchReservation();
    }

    private void Update()
    {
        UpdateFertilizationVisuals();

        if (isGoingToLarvaToFertilize)
        {
            if (assignedLarva == null)
            {
                CancelLarvaFertilizationFlow();
            }
            else if (HasReachedAssignedLarva())
            {
                ArriveAtLarvaAndStartFertilization();
                return;
            }
        }

        if (!isWorkingAtBench &&
            assignedBeeWorkbench != null &&
            currentAction != null &&
            currentAction.GetActionType() == ActionType.WorkingAtBench &&
            CanProgressCurrentAction())
        {
            BeginWorkbenchWork();
        }

        if (!isWorkingAtBench &&
            assignedBeeWorkbench != null &&
            currentAction != null &&
            currentAction.GetActionType() == ActionType.WorkingAtBench &&
            !hasLoggedWorkbenchArrival &&
            CanProgressCurrentAction())
        {
            hasLoggedWorkbenchArrival = true;
            Debug.Log("[Ape] Un'ape ha raggiunto la workbench. Il lavoro non parte ancora automaticamente.");
        }

        if (!movementSyncPending)
            return;

        SyncMovementWithCurrentAction();
    }

    private void HandleTickPassed(int currentTick)
    {
        if (larvaFertilizationCooldownTicks > 0)
            larvaFertilizationCooldownTicks--;

        tickLife--;
        if (tickLife <= 0)
        {
            Die();
            return;
        }

        if (isFertilizingLarva)
        {
            larvaFertilizationTicksRemaining--;

            if (currentAction != null)
                actionProgress = Mathf.Clamp(currentAction.GetDuration() - larvaFertilizationTicksRemaining, 0, currentAction.GetDuration());

            if (larvaFertilizationTicksRemaining <= 0)
                FinishLarvaFertilization();

            if (selected)
                RefreshSelectedBeeInfoPanel();
            return;
        }

        if (isWorkingAtBench)
        {
            UpdateCurrentAction();

            if (selected)
                RefreshSelectedBeeInfoPanel();
            return;
        }

        if (isGoingToLarvaToFertilize)
        {
            if (selected)
                RefreshSelectedBeeInfoPanel();
            return;
        }

        EnsureFallbackWanderingAction();

        if (isSleeping)
        {
            sleepTicksRemaining--;

            if (currentAction != null && currentAction.GetActionType() == ActionType.Sleeping)
                actionProgress = Mathf.Clamp(currentAction.GetDuration() - sleepTicksRemaining, 0, currentAction.GetDuration());

            if (sleepTicksRemaining <= 0)
            {
                isSleeping = false;
                lastWakeTick = currentTick;
                UpdateSleepStateVisuals(false);
                currentAction = null;
                actionProgress = 0;
                movementSyncPending = true;
                Debug.Log("[Ape] Un'ape si e svegliata.");
            }
            else
            {
                // Debug.Log("Sto dormendo ancora per " + sleepTicksRemaining + " tick");
                if (selected)
                    RefreshSelectedBeeInfoPanel();
                return;
            }
        }

        bool shouldBeSleeping = currentTick - lastWakeTick >= awakeDurationTicks;

        if (currentTick - lastMealTick >= ticksBetweenMeals)
        {
            Eat();
            if (shouldBeSleeping)
                ApplySleepPenalty();
            return;
        }

        if (shouldBeSleeping)
        {
            TryQueueSleepAction();
        }

        TryQueueLarvaFertilizationAction();

        UpdateCurrentAction();
        SyncMovementWithCurrentAction();

        if (selected)
            RefreshSelectedBeeInfoPanel();
    }

    private void Eat()
    {
        if (ResourcesManager.Instance.Consume(GameResource.Food, amountToEat))
        {
            if (TimeManager.Instance != null)
            {
                lastMealTick = TimeManager.Instance.TotalTicks;
                Debug.Log("[Ape] Un'ape ha mangiato.");
            }
            else
            {
                // Debug.Log("TimeManager is NULL !!!");
            }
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
            return Mathf.RoundToInt(Mathf.Lerp(1f, 2f, t) * TicksPerDay);
        }

        float lowT = Mathf.InverseLerp(3f, 5f, hunger);
        return Mathf.RoundToInt(Mathf.Lerp(0.5f, 1f, lowT) * TicksPerDay);
    }

    private int CalculateSleepDurationTicks()
    {
        float t = Mathf.InverseLerp(3.75f, 6.25f, energy);
        float sleepHours = Mathf.Lerp(5f, 12f, t);
        return Mathf.RoundToInt(sleepHours * TicksPerGameHour);
    }

    private int CalculateLifeTicks()
    {
        float t = Mathf.InverseLerp(2.5f, 8.5f, lifeSpan);
        float daysToLive = Mathf.Lerp(15f, 35f, t);
        return Mathf.RoundToInt(daysToLive * TicksPerDay);
    }

    private void StartSleeping()
    {
        isSleeping = true;
        UpdateSleepStateVisuals(true);
    }

    private void StartSleepingAction(int durationTicks)
    {
        isSleeping = true;
        sleepTicksRemaining = durationTicks;
        UpdateSleepStateVisuals(true);
        Debug.Log("[Ape] Un'ape si e addormentata.");
    }

    private void ApplySleepPenalty()
    {
        energy = Mathf.Min(6.25f, energy + 0.1f);
        sleepDurationTicks = CalculateSleepDurationTicks();
        awakeDurationTicks = TicksPerDay - sleepDurationTicks;
    }

    private void Die()
    {
        Destroy(gameObject);
    }

    private void UpdateSleepStateVisuals(bool sleeping)
    {
        if (beeAgent != null)
            beeAgent.SetSleeping(sleeping);

        if (beeSpriteRenderer != null)
            beeSpriteRenderer.color = sleeping ? sleepingColor : awakeColor;
    }

    private void UpdateFertilizationVisuals()
    {
        if (beeSpriteRenderer == null || !isFertilizingLarva)
            return;

        float glowT = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
        beeSpriteRenderer.color = Color.Lerp(fertilizingLarvaColor, fertilizingLarvaGlowColor, glowT);
    }

    // Prova a mettere in coda la fertilizzazione di una larva usando una probabilita
    // che cresce con la dolcezza dell'ape. Non interrompe l'azione corrente.
    private void TryQueueLarvaFertilizationAction()
    {
        if (larvaFertilizationCooldownTicks > 0 || isGoingToLarvaToFertilize || isFertilizingLarva || isSleeping)
            return;

        if (HasQueuedOrActiveFertilizationAction())
            return;

        float triggerChance = GetLarvaFertilizationTriggerChance();
        if (UnityEngine.Random.value > triggerChance)
            return;

        TryStartLarvaFertilizationFlow();
    }

    // Chiede al ministero una larva e aggiunge la fertilizzazione in coda.
    // L'ape iniziera davvero a raggiungere la larva solo quando questa azione entrera in currentAction.
    public bool TryStartLarvaFertilizationFlow()
    {
        if (larvaFertilizationCooldownTicks > 0 || isGoingToLarvaToFertilize || isFertilizingLarva || isSleeping)
            return false;

        if (HasQueuedOrActiveFertilizationAction())
            return false;

        if (MinistryOfNatality.Instance == null)
            return false;

        Larva larvaToFertilize = MinistryOfNatality.Instance.GetRandomLarvaToFertilize();
        if (larvaToFertilize == null)
            return false;

        assignedLarva = larvaToFertilize;
        pendingActions.Add(new BeeAction(ActionType.Fertilizing, GetLarvaWorldPositionOnMovementPlane(larvaToFertilize), TicksPerGameHour));
        Debug.Log("[Ape] Un'ape va a fertilizzare una larva.");

        if (selected)
            RefreshSelectedBeeInfoPanel();

        return true;
    }

    private void ArriveAtLarvaAndStartFertilization()
    {
        Vector3 larvaWorldPosition = GetAssignedLarvaWorldPosition();

        if (beeAgent != null)
            beeAgent.SnapToPositionAndIdle(larvaWorldPosition);
        else
            transform.position = larvaWorldPosition;

        isGoingToLarvaToFertilize = false;
        isFertilizingLarva = true;
        larvaFertilizationTicksRemaining = TicksPerGameHour;
        currentAction = new BeeAction(ActionType.Fertilizing, larvaWorldPosition, TicksPerGameHour);
        actionProgress = 0;
        movementSyncPending = false;

        if (beeSpriteRenderer != null)
        {
            beeSpriteRenderer.color = fertilizingLarvaColor;
            SpriteRenderer larvaSpriteRenderer = assignedLarva != null ? assignedLarva.GetComponent<SpriteRenderer>() : null;
            beeSpriteRenderer.sortingOrder = larvaSpriteRenderer != null
                ? larvaSpriteRenderer.sortingOrder + 1
                : defaultSortingOrder + 1;
        }

        Debug.Log("[Ape] Un'ape ha iniziato a fertilizzare una larva.");
        FertilizeAssignedLarva();
    }

    private void FertilizeAssignedLarva()
    {
        if (assignedLarva == null)
            return;

        assignedLarva.ReceiveSpeciesGenes(GetSpeciesGenes());
        larvaFertilizationCooldownTicks = TicksPerDay;
    }

    private void FinishLarvaFertilization()
    {
        isFertilizingLarva = false;
        larvaFertilizationTicksRemaining = 0;
        assignedLarva = null;

        if (beeSpriteRenderer != null)
        {
            beeSpriteRenderer.color = awakeColor;
            beeSpriteRenderer.sortingOrder = defaultSortingOrder;
        }

        currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
        actionProgress = 0;
        movementSyncPending = true;
        SyncMovementWithCurrentAction();

        Debug.Log("[Ape] Un'ape ha finito di fertilizzare una larva.");

        if (selected)
            RefreshSelectedBeeInfoPanel();
    }

    private void CancelLarvaFertilizationFlow()
    {
        assignedLarva = null;
        isGoingToLarvaToFertilize = false;
        isFertilizingLarva = false;
        larvaFertilizationTicksRemaining = 0;

        if (beeSpriteRenderer != null)
        {
            beeSpriteRenderer.color = awakeColor;
            beeSpriteRenderer.sortingOrder = defaultSortingOrder;
        }

        EnsureFallbackWanderingAction();
        actionProgress = 0;
        movementSyncPending = true;
    }

    private Vector3 GetAssignedLarvaWorldPosition()
    {
        if (assignedLarva == null)
            return transform.position;

        return GetLarvaWorldPositionOnMovementPlane(assignedLarva);
    }

    private Vector3 GetLarvaWorldPositionOnMovementPlane(Larva larva)
    {
        if (larva == null)
            return transform.position;

        Vector3 larvaPosition = larva.transform.position;
        return new Vector3(larvaPosition.x, larvaPosition.y, movementPlaneZ);
    }

    private bool HasReachedAssignedLarva()
    {
        if (assignedLarva == null)
            return false;

        Vector2 currentPosition2D = new Vector2(transform.position.x, transform.position.y);
        Vector2 larvaPosition2D = new Vector2(assignedLarva.transform.position.x, assignedLarva.transform.position.y);
        return Vector2.Distance(currentPosition2D, larvaPosition2D) <= ActionDestinationTolerance;
    }

    private void UpdateCurrentAction()
    {
        if (currentAction != null && !isSleeping && !isGoingToLarvaToFertilize && !isFertilizingLarva && CanProgressCurrentAction())
            actionProgress++;

        if (currentAction != null && actionProgress >= currentAction.GetDuration())
        {
            CompleteCurrentAction();
            currentAction = null;
            actionProgress = 0;
        }

        if (currentAction == null)
        {
            if (pendingActions.Count > 0)
            {
                currentAction = pendingActions[0];
                pendingActions.RemoveAt(0);

                if (currentAction.GetActionType() == ActionType.Sleeping)
                {
                    StartSleepingAction(currentAction.GetDuration());
                }
                else if (currentAction.GetActionType() == ActionType.Fertilizing && assignedLarva != null)
                {
                    isGoingToLarvaToFertilize = true;
                    currentAction = new BeeAction(ActionType.Fertilizing, GetAssignedLarvaWorldPosition(), TicksPerGameHour);
                }
                else if (currentAction.GetActionType() == ActionType.WorkingAtBench && assignedBeeWorkbench != null)
                {
                    Debug.Log("[Ape] Un'azione di lavoro e diventata l'azione corrente.");
                    currentAction = new BeeAction(
                        ActionType.WorkingAtBench,
                        assignedBeeWorkbench.GetInteractionWorldPosition(transform.position.z),
                        assignedBeeWorkbench.GetDefaultWorkTime()
                    );
                }
            }
            else
            {
                currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
            }

            actionProgress = 0;
            movementSyncPending = true;
        }
    }

    private void BeginWorkbenchWork()
    {
        if (assignedBeeWorkbench == null || currentAction == null)
            return;

        int defaultWorkTicks = assignedBeeWorkbench.GetDefaultWorkTime();
        int effectiveWorkTicks = CalculateEffectiveWorkbenchDuration(defaultWorkTicks);

        currentAction = new BeeAction(
            ActionType.WorkingAtBench,
            Vector3.zero,
            effectiveWorkTicks
        );

        actionProgress = 0;
        isWorkingAtBench = true;
        hasLoggedWorkbenchArrival = true;
        movementSyncPending = false;

        if (beeAgent != null)
            beeAgent.SetIdle();

        assignedBeeWorkbench.StartWork(this, effectiveWorkTicks);

        if (beeSpriteRenderer != null)
            beeSpriteRenderer.color = workingAtBenchColor;

        Debug.Log($"[Ape] Un'ape ha iniziato a lavorare alla workbench per {effectiveWorkTicks} tick.");
    }

    private int CalculateEffectiveWorkbenchDuration(int defaultWorkTicks)
    {
        float normalizedWorkSpeed = Mathf.InverseLerp(2f, 10f, workSpeed);
        float durationMultiplier = Mathf.Lerp(3f, 0.3f, normalizedWorkSpeed);
        int effectiveTicks = Mathf.RoundToInt(defaultWorkTicks * durationMultiplier);
        return Mathf.Clamp(effectiveTicks, 3, 30);
    }
    private bool HasQueuedOrActiveFertilizationAction()
    {
        if (assignedLarva != null || isGoingToLarvaToFertilize || isFertilizingLarva)
            return true;

        if (currentAction != null && currentAction.GetActionType() == ActionType.Fertilizing)
            return true;

        for (int i = 0; i < pendingActions.Count; i++)
        {
            if (pendingActions[i].GetActionType() == ActionType.Fertilizing)
                return true;
        }

        return false;
    }

    private bool HasQueuedOrActiveSleepAction()
    {
        if (isSleeping)
            return true;

        if (currentAction != null && currentAction.GetActionType() == ActionType.Sleeping)
            return true;

        for (int i = 0; i < pendingActions.Count; i++)
        {
            if (pendingActions[i].GetActionType() == ActionType.Sleeping)
                return true;
        }

        return false;
    }

    private void TryQueueSleepAction()
    {
        if (isSleeping || isWorkingAtBench || HasQueuedOrActiveSleepAction())
            return;

        pendingActions.Add(new BeeAction(ActionType.Sleeping, Vector3.zero, sleepDurationTicks));
    }

    private bool HasQueuedOrActiveWorkbenchAction()
    {
        if (assignedBeeWorkbench != null)
            return true;

        if (currentAction != null && currentAction.GetActionType() == ActionType.WorkingAtBench)
            return true;

        for (int i = 0; i < pendingActions.Count; i++)
        {
            if (pendingActions[i].GetActionType() == ActionType.WorkingAtBench)
                return true;
        }

        return false;
    }

    // Con sweetness minima la probabilita per tick resta bassa, mentre con api piu dolci
    // sale abbastanza da far partire la fertilizzazione con maggiore frequenza.
    private float GetLarvaFertilizationTriggerChance()
    {
        float normalizedSweetness = Mathf.InverseLerp(2f, 7f, sweetness);
        return Mathf.Lerp(0.0025f, 0.025f, normalizedSweetness);
    }

    private void CompleteCurrentAction()
    {
        if (currentAction == null)
            return;

        if (currentAction.GetActionType() == ActionType.WorkingAtBench)
        {
            Debug.Log("[Ape] Un'azione di lavoro e terminata.");

            if (beeSpriteRenderer != null)
                beeSpriteRenderer.color = awakeColor;

            ReleaseAssignedWorkbenchReservation();
            isWorkingAtBench = false;
            hasLoggedWorkbenchArrival = false;
        }
    }

    private void ReleaseAssignedWorkbenchReservation()
    {
        if (assignedBeeWorkbench == null)
            return;

        assignedBeeWorkbench.ReleaseSlot(this);
        assignedBeeWorkbench = null;
        hasLoggedWorkbenchArrival = false;
    }
    private void EnsureFallbackWanderingAction()
    {
        if (currentAction != null || pendingActions.Count > 0)
            return;

        currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
        actionProgress = 0;
    }

    private void SyncMovementWithCurrentAction()
    {
        if (beeAgent == null || currentAction == null)
            return;

        if (isWorkingAtBench)
        {
            beeAgent.SetIdle();
            movementSyncPending = false;
            return;
        }

        if (!beeAgent.IsReady)
        {
            movementSyncPending = true;
            return;
        }

        ActionType actionType = currentAction.GetActionType();
        bool hasDestination = currentAction.HasDestination();
        Vector3 destination = currentAction.GetDestination();
        bool shouldWander = actionType == ActionType.Wandering;
        bool shouldMoveToTarget = !shouldWander && hasDestination;
        bool shouldStayIdle = !shouldWander && !hasDestination;

        bool agentAlreadyAligned =
            (shouldWander && beeAgent.CurrentState == BeeState.Wander) ||
            (shouldMoveToTarget && beeAgent.CurrentState == BeeState.MovingToTarget) ||
            (shouldStayIdle && beeAgent.CurrentState == BeeState.Idle);

        if (hasAppliedMovementAction &&
            lastAppliedMovementActionType == actionType &&
            lastAppliedMovementHadDestination == hasDestination &&
            agentAlreadyAligned &&
            (!hasDestination || Vector3.Distance(lastAppliedMovementDestination, destination) <= ActionDestinationTolerance))
        {
            movementSyncPending = false;
            return;
        }

        if (shouldWander)
            beeAgent.StartWandering();
        else if (shouldMoveToTarget)
            beeAgent.SetDestination(destination);
        else
            beeAgent.SetIdle();

        hasAppliedMovementAction = true;
        lastAppliedMovementActionType = actionType;
        lastAppliedMovementHadDestination = hasDestination;
        lastAppliedMovementDestination = destination;
        movementSyncPending = false;
    }

    private bool CanProgressCurrentAction()
    {
        if (currentAction == null)
            return false;

        if (!currentAction.HasDestination())
            return true;

        return Vector3.Distance(transform.position, currentAction.GetDestination()) <= ActionDestinationTolerance;
    }

    private string GetSleepStatusText()
    {
        if (isSleeping)
            return $"Sto dormendo ancora per {sleepTicksRemaining} tick";

        int ticksUntilSleep = Mathf.Max(0, awakeDurationTicks - (TimeManager.Instance != null ? TimeManager.Instance.TotalTicks - lastWakeTick : 0));
        return $"Mi addormentero tra {ticksUntilSleep} tick";
    }

    private void RefreshSelectedBeeInfoPanel()
    {
        if (!selected || BeeInfoPanelManager.Instance == null)
            return;

        BeeInfoPanelManager.Instance.ShowBeeInfo(this);
        BeeInfoPanelManager.Instance.UpdateActionVisuals(
            currentAction,
            pendingActions,
            currentAction != null ? currentAction.GetDuration() : 0,
            actionProgress
        );
    }
}

















