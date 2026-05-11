using UnityEngine;
using System.Collections.Generic;
using Bees;

// Gestisce stats, bisogni e ciclo di vita di una singola ape.
public class Bee : MonoBehaviour
{
    // Numero di tick che compongono una giornata completa in-game.
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int TicksPerDay = HoursPerDay * TicksPerGameHour;

    // Distanza massima entro cui consideriamo l'ape arrivata alla destinazione di un'azione.
    private const float ActionDestinationTolerance = 0.1f;

    // Numero di nuovi tick equivalenti a un vecchio tick del sistema precedente.
    // Serve per mantenere lo stesso bilanciamento dopo l'aumento di granularita.
    private const int LegacyTickMultiplier = TicksPerGameHour;

    // Registry contenente tutte le definizioni ScriptableObject delle specie di ape.
    [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;

    // Riferimento opzionale allo SpriteRenderer del placeholder dell'ape.
    // Se non assegnato viene cercato automaticamente sullo stesso GameObject.
    [SerializeField] private SpriteRenderer beeSpriteRenderer;

    // Colore usato per indicare che l'ape sta dormendo e non e disponibile.
    [SerializeField] private Color sleepingColor = Color.black;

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

    // Lista delle azioni ancora da eseguire, in coda.
    private List<BeeAction> pendingActions = new List<BeeAction>();

    private int actionProgress;

    // Azione che l'ape sta eseguendo in questo momento.
    private BeeAction currentAction;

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

    // True se questa ape e attualmente la selezione attiva del giocatore.
    private bool selected;

    // Colore originale del placeholder, ripristinato quando l'ape si sveglia.
    private Color awakeColor;

    // Riferimento al controller di movimento/navmesh dell'ape.
    private BeeAgent beeAgent;

    // Cache dell'ultimo "intento di movimento" applicato al BeeAgent,
    // utile per evitare di reinviare gli stessi comandi a ogni tick.
    private bool hasAppliedMovementAction;
    private ActionType lastAppliedMovementActionType;
    private Vector3 lastAppliedMovementDestination;
    private bool lastAppliedMovementHadDestination;

    // True se esiste un cambio azione/movimento ancora da applicare appena BeeAgent e pronto.
    private bool movementSyncPending;

    // Cacha i componenti locali usati per pilotare movimento e feedback visivo del sonno.
    private void Awake()
    {
        beeAgent = GetComponent<BeeAgent>();

        if (beeSpriteRenderer == null)
            beeSpriteRenderer = GetComponent<SpriteRenderer>();

        if (beeSpriteRenderer != null)
            awakeColor = beeSpriteRenderer.color;
    }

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
        selected = false;
        actionProgress = 0;
        currentAction = null;
        pendingActions.Clear();
        EnsureFallbackWanderingAction();
        hasAppliedMovementAction = false;
        movementSyncPending = true;
        SyncMovementWithCurrentAction();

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

    // Legge i dati delle specie dai rispettivi ScriptableObject e applica:
    // 1) i modificatori di stats delle specie
    // 2) il calcolo della quantita di cibo da mangiare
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

    // Applica un singolo modificatore di stat preso da uno ScriptableObject specie.
    // Alcune stats possono essere "bloccate" se una specie usa l'operazione Set.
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

    // Rappresentazione testuale dell'ape utile per debug in console.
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
            $"  SleepStatus: {GetSleepStatusText()}\n" +
            $"  CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}\n" +
            $"  PendingActionsCount: {pendingActions.Count}";
    }

    // Restituisce se l'ape e selezionata in questo momento.
    public bool IsSelected()
    {
        return selected;
    }

    // Quantita di cibo consumata a ogni pasto dall'ape.
    public int GetAmountToEat()
    {
        return amountToEat;
    }

    // Intervallo in tick tra un pasto e il successivo.
    public int GetTicksBetweenMeals()
    {
        return ticksBetweenMeals;
    }

    // Restituisce una copia delle specie che compongono l'ape.
    // Utile per trasmettere i geni a una larva senza esporre l'array interno.
    public BeeSpecies[] GetSpeciesGenes()
    {
        return species != null ? (BeeSpecies[])species.Clone() : new BeeSpecies[0];
    }

    // Restituisce quante unita di cibo questa ape consuma mediamente in un giorno.
    public float GetDailyFoodConsumption()
    {
        if (ticksBetweenMeals <= 0)
            return 0f;

        return amountToEat * ((float)TicksPerDay / ticksBetweenMeals);
    }

    // Imposta lo stato di selezione dell'ape.
    public void SetSelected(bool isSelected)
    {
        selected = isSelected;

        if (selected)
        {
            EnsureFallbackWanderingAction();
            RefreshSelectedBeeInfoPanel();
        }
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

        if (selected)
            BeeClickHandler.ClearSelection();
    }

    // Tenta di applicare appena possibile il comando di movimento corrente.
    // Serve a evitare il ritardo fra Initialize() e il momento in cui BeeAgent diventa pronto.
    private void Update()
    {
        if (!movementSyncPending)
            return;

        SyncMovementWithCurrentAction();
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

        // Garantisce che l'ape abbia sempre almeno uno stato logico coerente
        // anche quando non ci sono task espliciti in coda.
        EnsureFallbackWanderingAction();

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
                UpdateSleepStateVisuals(false);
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

        UpdateCurrentAction();
        SyncMovementWithCurrentAction();

        if (selected)
            RefreshSelectedBeeInfoPanel();
    }

    // Prova a far mangiare l'ape consumando Food dal ResourcesManager.
    // Se il cibo manca, la stat hunger peggiora.
    private void Eat()
    {
        if (ResourcesManager.Instance.Consume(GameResource.Food, amountToEat))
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
            return Mathf.RoundToInt(Mathf.Lerp(1f, 2f, t) * TicksPerDay);
        }

        float lowT = Mathf.InverseLerp(3f, 5f, hunger);
        return Mathf.RoundToInt(Mathf.Lerp(0.5f, 1f, lowT) * TicksPerDay);
    }

    // Converte la stat Energy in tick di sonno per ciclo giornaliero.
    // Energy piu alta = piu ore di sonno richieste.
    private int CalculateSleepDurationTicks()
    {
        float t = Mathf.InverseLerp(3.75f, 6.25f, energy);
        float sleepHours = Mathf.Lerp(5f, 12f, t);
        return Mathf.RoundToInt(sleepHours * TicksPerGameHour);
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
        UpdateSleepStateVisuals(true);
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

    // Aggiorna sia il wandering su NavMesh sia il colore dello sprite in base allo stato di sonno.
    private void UpdateSleepStateVisuals(bool sleeping)
    {
        if (beeAgent != null)
            beeAgent.SetSleeping(sleeping);

        if (beeSpriteRenderer != null)
            beeSpriteRenderer.color = sleeping ? sleepingColor : awakeColor;
    }

    // Gestisce l'azione corrente dell'ape:
    // - se l'azione e in corso e l'ape puo progredire, incrementa il progresso
    // - se l'azione e finita o non esiste, prova a prendere la prossima dalla coda
    private void UpdateCurrentAction()
    {
        if (currentAction != null && !isSleeping && CanProgressCurrentAction())
            actionProgress++;

        if (currentAction != null && actionProgress >= currentAction.GetDuration())
        {
            currentAction = null;
            actionProgress = 0;
        }

        if (currentAction == null)
        {
            if (pendingActions.Count > 0)
            {
                currentAction = pendingActions[0];
                pendingActions.RemoveAt(0);
            }
            else
            {
                // Se l'ape non ha alcuna azione assegnata, ricade automaticamente
                // in un singolo tick di wandering, cosi il suo stato base resta
                // coerente sia nel gameplay sia nella UI.
                currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
            }

            actionProgress = 0;
            movementSyncPending = true;
        }
    }

    // Se non esistono ne azione corrente ne azioni in coda, assegna subito
    // un singolo tick di wandering come fallback logico e visivo.
    private void EnsureFallbackWanderingAction()
    {
        if (currentAction != null || pendingActions.Count > 0)
            return;

        currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
        actionProgress = 0;
    }

    // Allinea il comportamento pratico del BeeAgent con l'azione "burocratica" corrente.
    // In questo modo il movimento reale non va piu per conto suo rispetto a currentAction.
    private void SyncMovementWithCurrentAction()
    {
        if (beeAgent == null || currentAction == null)
            return;

        // Bee.Initialize puo partire prima che BeeAgent abbia finito Start().
        // In quel caso non dobbiamo "consumare" il comando di wandering/destinazione,
        // altrimenti l'ape resta ferma pur avendo un'azione valida.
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
        {
            beeAgent.StartWandering();
        }
        else if (shouldMoveToTarget)
        {
            beeAgent.SetDestination(destination);
        }
        else
        {
            beeAgent.SetIdle();
        }

        hasAppliedMovementAction = true;
        lastAppliedMovementActionType = actionType;
        lastAppliedMovementHadDestination = hasDestination;
        lastAppliedMovementDestination = destination;
        movementSyncPending = false;
    }

    // Restituisce true se l'ape puo avanzare il progresso dell'azione corrente in questo tick.
    // Le azioni senza destinazione progrediscono automaticamente; quelle con destinazione
    // richiedono che l'ape sia arrivata abbastanza vicino al target.
    private bool CanProgressCurrentAction()
    {
        if (currentAction == null)
            return false;

        if (!currentAction.HasDestination())
            return true;

        return Vector3.Distance(transform.position, currentAction.GetDestination()) <= ActionDestinationTolerance;
    }

    // Restituisce una descrizione leggibile dello stato attuale del sonno.
    private string GetSleepStatusText()
    {
        if (isSleeping)
            return $"Sto dormendo ancora per {sleepTicksRemaining} tick";

        int ticksUntilSleep = Mathf.Max(0, awakeDurationTicks - (TimeManager.Instance != null ? TimeManager.Instance.TotalTicks - lastWakeTick : 0));
        return $"Mi addormentero tra {ticksUntilSleep} tick";
    }

    // Aggiorna il pannello info dell'ape selezionata con testo e icone delle azioni.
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
