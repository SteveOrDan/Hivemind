using Bees;
using UnityEngine;

// Gestisce il comportamento dell'ape regina.
// La regina:
// - e immortale
// - non mangia
// - quando e sveglia vaga per la maggior parte del tempo
// - ogni 6 minuti reali da sveglia prova a deporre una larva
// - dorme per una durata randomica compresa fra gli estremi del sonno delle api normali
public class QueenBee : MonoBehaviour
{
    // Numero di tick che compongono una giornata completa in-game.
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int TicksPerDay = HoursPerDay * TicksPerGameHour;

    // Distanza massima entro cui consideriamo la regina arrivata alla nursery sul piano 2D.
    private const float NurseryArrivalTolerance = 0.15f;

    // Range in ore del sonno della regina, derivato dagli estremi delle api normali.
    private const int MinSleepDurationHours = 5;
    private const int MaxSleepDurationHours = 12;

    // Intervallo fisso della deposizione:
    // 6 minuti reali = 360 secondi = 36 tick con 10 secondi per tick.
    private const int LayLarvaeIntervalTicks = 36;

    // Numero di nuovi tick equivalenti a un vecchio tick del sistema precedente.
    private const int LegacyTickMultiplier = TicksPerGameHour;

    // Riferimento opzionale allo sprite della regina per feedback visivo del sonno.
    [SerializeField] private SpriteRenderer queenSpriteRenderer;

    // Colore usato mentre la regina dorme.
    [SerializeField] private Color sleepingColor = Color.black;

    // Colore usato per mostrare che la regina sta deponendo una larva.
    [SerializeField] private Color layingLarvaColor = Color.blue;

    // Override opzionale del counter deposizione espresso direttamente in tick.
    // Se vale 0 viene usato il valore di default pari a 6 minuti reali.
    [SerializeField] private int layLarvaeIntervalTicksOverride = 0;

    // Nursery attualmente assegnata alla regina per la deposizione in corso.
    private Nurcery assignedNurcery;

    // Colore originale da ripristinare quando la regina si sveglia.
    private Color awakeColor;

    // Controller di movimento/navmesh dedicato alla regina.
    private QueenBeeAgent queenBeeAgent;

    // Azione corrente della regina: quando e sveglia e quasi sempre wandering.
    private BeeAction currentAction;

    // Tick dell'ultimo risveglio.
    private int lastWakeTick;

    // Numero di tick che la regina trascorre sveglia prima del prossimo sonno.
    private int awakeDurationTicks;

    // Numero di tick di sonno da completare nel ciclo attuale.
    private int sleepTicksRemaining;

    // True se la regina e attualmente addormentata.
    private bool isSleeping;

    // True se la regina e attualmente selezionata dal giocatore.
    private bool selected;

    // Countdown in tick alla prossima deposizione larve.
    private int ticksUntilLayLarvae;

    // True se la regina e in viaggio verso la nursery per deporre.
    private bool isGoingToNurseryToLayLarva;

    // True se la regina sta deponendo la larva ed e temporaneamente blu.
    private bool isLayingLarva;

    // Tick residui durante i quali la regina resta blu mentre depone.
    private int layLarvaTicksRemaining;

    // True se esiste ancora un comando di movimento da applicare appena BeeAgent e pronto.
    private bool movementSyncPending;

    // Cacha i componenti locali e prepara i colori di awake/sleep.
    private void Awake()
    {
        CacheQueenAgentReference();

        if (queenSpriteRenderer == null)
            queenSpriteRenderer = GetComponent<SpriteRenderer>();

        if (queenSpriteRenderer != null)
            awakeColor = queenSpriteRenderer.color;

        Debug.Log($"[QueenBee] Awake on {name}. Agent found: {queenBeeAgent != null}. Nursery target: {GetNurserySourcePosition()}");
    }

    // Inizializza il ciclo iniziale della regina e la mette subito in wandering.
    private void Start()
    {
        CacheQueenAgentReference();

        int currentTick = TimeManager.Instance != null ? TimeManager.Instance.TotalTicks : 0;

        lastWakeTick = currentTick;
        isSleeping = false;
        selected = false;
        sleepTicksRemaining = 0;

        PrepareNextSleepCycle();
        ResetLayLarvaeCountdown();
        SetCurrentActionToWandering();
        movementSyncPending = true;

        Debug.Log($"[QueenBee] Start on {name}. CurrentTick: {currentTick}, AwakeDuration: {awakeDurationTicks}, TicksUntilLayLarvae: {ticksUntilLayLarvae}, CurrentAction: {currentAction}");

        ApplyMovementFromCurrentState();
    }

    // Sottoscrive la regina ai tick globali del gioco.
    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;

        Debug.Log($"[QueenBee] OnEnable on {name}. Subscribed to TimeManager: {TimeManager.Instance != null}");
    }

    // Rimuove la sottoscrizione ai tick per evitare callback su oggetti disattivati/distrutti.
    private void OnDisable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;

        if (selected)
            QueenBeeClickHandler.ClearSelection();

        Debug.Log($"[QueenBee] OnDisable on {name}.");
    }

    // Ritenta il sync del movimento finche l'agente navmesh non e pronto a ricevere l'ordine.
    private void Update()
    {
        CacheQueenAgentReference();

        if (isGoingToNurseryToLayLarva && HasReachedNursery())
        {
            Debug.Log($"[QueenBee] {name} detected nursery arrival. Position: {transform.position}, Target2D: {GetNurseryWorldPosition()}");
            ArriveAtNurseryAndStartLayLarvae();
            return;
        }

        if (!movementSyncPending)
            return;

        Debug.Log($"[QueenBee] {name} retrying movement sync. CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}, Sleeping: {isSleeping}");
        ApplyMovementFromCurrentState();
    }

    // Gestisce il loop principale della regina:
    // - se dorme, scala solo il sonno
    // - se e sveglia, scala il conto alla deposizione
    // - quando e ora di dormire, interrompe wandering e si addormenta
    private void HandleTickPassed(int currentTick)
    {
        if (isSleeping)
        {
            sleepTicksRemaining--;
            Debug.Log($"[QueenBee] {name} sleeping. Remaining sleep ticks: {sleepTicksRemaining}");

            if (sleepTicksRemaining <= 0)
            {
                Debug.Log($"[QueenBee] {name} woke up at tick {currentTick}.");
                WakeUp(currentTick);
            }

            return;
        }

        if (isLayingLarva)
        {
            layLarvaTicksRemaining--;
            Debug.Log($"[QueenBee] {name} is laying larva. Remaining blue ticks: {layLarvaTicksRemaining}");

            if (layLarvaTicksRemaining <= 0)
                FinishLayLarvae();

            return;
        }

        if (isGoingToNurseryToLayLarva)
        {
            Debug.Log($"[QueenBee] {name} still going to nursery. Position: {transform.position}, Target2D: {GetNurseryWorldPosition()}, Distance2D: {GetNurseryDistance2D()}");
            return;
        }

        ticksUntilLayLarvae--;
        Debug.Log($"[QueenBee] {name} tick {currentTick}. TicksUntilLayLarvae after decrement: {ticksUntilLayLarvae}. Position: {transform.position}. CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}");

        if (ticksUntilLayLarvae <= 0)
        {
            Debug.Log($"[QueenBee] {name} wants to lay larvae now. Counter expired at tick {currentTick}.");
            TryStartLayLarvaeFlow();
        }

        if (currentTick - lastWakeTick >= awakeDurationTicks)
        {
            Debug.Log($"[QueenBee] {name} reached sleep threshold. CurrentTick: {currentTick}, LastWakeTick: {lastWakeTick}, AwakeDuration: {awakeDurationTicks}");
            StartSleeping();
        }

        if (selected)
            RefreshSelectedQueenInfoPanel();
    }

    // Restituisce se la regina e selezionata in questo momento.
    public bool IsSelected()
    {
        return selected;
    }

    // Imposta lo stato di selezione della regina.
    public void SetSelected(bool isSelected)
    {
        selected = isSelected;

        Debug.Log($"[QueenBee] {name} selection changed. Selected: {selected}");

        if (selected)
            RefreshSelectedQueenInfoPanel();
    }

    // Rappresentazione testuale della regina per il pannello info.
    public override string ToString()
    {
        return
            "QueenBee\n" +
            "{\n" +
            $"  Selected: {selected}\n" +
            $"  IsSleeping: {isSleeping}\n" +
            $"  SleepStatus: {GetSleepStatusText()}\n" +
            $"  CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}\n" +
            $"  TicksUntilLayLarvae: {ticksUntilLayLarvae}\n" +
            $"  GoingToNursery: {isGoingToNurseryToLayLarva}\n" +
            $"  IsLayingLarva: {isLayingLarva}\n" +
            $"  NurseryPosition: {GetNurserySourcePosition()}\n" +
            $"  AssignedNurceryId: {(assignedNurcery != null ? assignedNurcery.Id.ToString() : "None")}\n" +
            "}";
    }

    // Fa entrare la regina nel sonno, fermando il wandering e il countdown delle larve.
    private void StartSleeping()
    {
        isSleeping = true;
        currentAction = null;
        sleepTicksRemaining = Random.Range(MinSleepDurationHours, MaxSleepDurationHours + 1) * TicksPerGameHour;

        if (queenBeeAgent != null)
            queenBeeAgent.SetSleeping(true);

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = sleepingColor;

        movementSyncPending = false;

        Debug.Log($"[QueenBee] {name} started sleeping. SleepTicksRemaining: {sleepTicksRemaining}");
    }

    // Risveglia la regina, prepara un nuovo ciclo awake/sleep e la rimette in wandering.
    private void WakeUp(int currentTick)
    {
        isSleeping = false;
        lastWakeTick = currentTick;

        PrepareNextSleepCycle();
        SetCurrentActionToWandering();

        if (queenBeeAgent != null)
            queenBeeAgent.SetSleeping(false);

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = awakeColor;

        movementSyncPending = true;

        Debug.Log($"[QueenBee] {name} wake-up complete. Tick: {currentTick}, AwakeDuration: {awakeDurationTicks}, CurrentAction: {currentAction}");

        ApplyMovementFromCurrentState();
    }

    // Avvia il flusso di deposizione se le scorte di cibo sono sufficienti e la nursery ha spazio.
    // Se una delle condizioni non e rispettata, il counter viene semplicemente resettato.
    private void TryStartLayLarvaeFlow()
    {
        float dailyConsumptionFood = BeeManager.Instance != null
            ? BeeManager.Instance.GetDailyFoodConsumptionRate()
            : 0f;

        float actualFood = ResourcesManager.Instance != null
            ? ResourcesManager.Instance.GetTotalResource(GameResource.Food)
            : 0;

        Debug.Log($"[QueenBee] {name} checking larva-laying conditions. ActualFood: {actualFood}, RequiredFood: {dailyConsumptionFood * 2f}, DailyConsumptionFood: {dailyConsumptionFood}");

        if (actualFood < dailyConsumptionFood * 2f)
        {
            Debug.Log($"[QueenBee] {name} cannot lay larvae: not enough food. Resetting lay countdown.");
            ResetLayLarvaeCountdown();
            return;
        }

        Nurcery availableNurcery = MinistryOfNatality.Instance != null
            ? MinistryOfNatality.Instance.GetFirstAvailableNurcery()
            : null;

        if (availableNurcery == null)
        {
            Debug.Log($"[QueenBee] {name} cannot lay larvae: no nursery has free slots. Resetting lay countdown.");
            ResetLayLarvaeCountdown();
            return;
        }

        assignedNurcery = availableNurcery;
        isGoingToNurseryToLayLarva = true;
        Vector3 nurseryWorldPosition = GetNurseryWorldPosition();
        currentAction = new BeeAction(ActionType.Fertilizing, nurseryWorldPosition, LegacyTickMultiplier);
        movementSyncPending = true;

        Debug.Log($"[QueenBee] {name} is going to nursery {assignedNurcery.Id} to lay larvae. CurrentPosition: {transform.position}, NurseryTarget2D: {nurseryWorldPosition}, CurrentAction: {currentAction}");

        ApplyMovementFromCurrentState();
    }

    // Appena la regina arriva vicino alla nursery, la fermiamo,
    // la allineiamo esattamente alla posizione target e avviamo la deposizione.
    private void ArriveAtNurseryAndStartLayLarvae()
    {
        Vector3 nurseryWorldPosition = GetNurseryWorldPosition();
        Debug.Log($"[QueenBee] {name} arrived near nursery. Snapping from {transform.position} to {nurseryWorldPosition} and starting larva laying.");
        if (queenBeeAgent != null)
        {
            // A velocita elevate il NavMeshAgent puo continuare la frenata per qualche frame:
            // facciamo quindi uno snap/warp esplicito prima di entrare in idle.
            queenBeeAgent.SnapToPositionAndIdle(nurseryWorldPosition);
        }
        else
        {
            transform.position = nurseryWorldPosition;
        }

        isGoingToNurseryToLayLarva = false;
        isLayingLarva = true;
        layLarvaTicksRemaining = LegacyTickMultiplier;
        currentAction = new BeeAction(ActionType.Fertilizing, nurseryWorldPosition, LegacyTickMultiplier);
        movementSyncPending = false;

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = layingLarvaColor;

        if (assignedNurcery != null)
            assignedNurcery.TryCreateLarva();

        Debug.Log($"[QueenBee] {name} has started laying a larva. Position after snap: {transform.position}");
    }

    // Conclude la deposizione, ripristina il colore e fa tornare la regina al wandering.
    private void FinishLayLarvae()
    {
        isLayingLarva = false;
        layLarvaTicksRemaining = 0;
        assignedNurcery = null;

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = awakeColor;

        ResetLayLarvaeCountdown();
        SetCurrentActionToWandering();
        movementSyncPending = true;

        Debug.Log($"[QueenBee] {name} finished laying larva. New lay countdown: {ticksUntilLayLarvae}. Returning to wandering.");

        ApplyMovementFromCurrentState();
    }

    // Restituisce true se la regina e abbastanza vicina alla nursery da poter deporre.
    // Il confronto viene fatto solo sul piano XY, perche la regina si muove con z fissata
    // sul piano 2D mentre la nursery serializzata puo avere uno z diverso.
    private bool HasReachedNursery()
    {
        float distance = GetNurseryDistance2D();
        bool hasReached = distance <= NurseryArrivalTolerance;

        if (hasReached)
            Debug.Log($"[QueenBee] {name} reached nursery tolerance. Distance: {distance}, Tolerance: {NurseryArrivalTolerance}");

        return hasReached;
    }

    // Restituisce la posizione della nursery riallineata al piano z attuale della regina,
    // cosi il target di movimento e il controllo di arrivo ragionano sullo stesso piano 2D.
    private Vector3 GetNurseryWorldPosition()
    {
        Vector3 sourcePosition = GetNurserySourcePosition();
        return new Vector3(sourcePosition.x, sourcePosition.y, transform.position.z);
    }

    // Restituisce la posizione sorgente della nursery, privilegiando la Nurcery reale se assegnata.
    private Vector3 GetNurserySourcePosition()
    {
        return assignedNurcery != null ? assignedNurcery.transform.position : Vector3.zero;
    }

    // Calcola la distanza 2D tra regina e nursery ignorando la differenza sull'asse z.
    private float GetNurseryDistance2D()
    {
        Vector2 queenPosition2D = new Vector2(transform.position.x, transform.position.y);
        Vector3 sourcePosition = GetNurserySourcePosition();
        Vector2 nurseryPosition2D = new Vector2(sourcePosition.x, sourcePosition.y);
        return Vector2.Distance(queenPosition2D, nurseryPosition2D);
    }

    // Reimposta il countdown fisso della prossima deposizione.
    private void ResetLayLarvaeCountdown()
    {
        ticksUntilLayLarvae = layLarvaeIntervalTicksOverride > 0
            ? layLarvaeIntervalTicksOverride
            : LayLarvaeIntervalTicks;
        Debug.Log($"[QueenBee] {name} reset lay-larvae countdown to {ticksUntilLayLarvae} tick.");
    }

    // Sceglie la durata del prossimo sonno e ricava di conseguenza la fase di veglia.
    private void PrepareNextSleepCycle()
    {
        int nextSleepDurationTicks = Random.Range(MinSleepDurationHours, MaxSleepDurationHours + 1) * TicksPerGameHour;
        awakeDurationTicks = TicksPerDay - nextSleepDurationTicks;
        Debug.Log($"[QueenBee] {name} prepared next sleep cycle. SleepDuration: {nextSleepDurationTicks}, AwakeDuration: {awakeDurationTicks}");
    }

    // Imposta formalmente la regina nello stato wandering.
    private void SetCurrentActionToWandering()
    {
        currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
        Debug.Log($"[QueenBee] {name} set current action to wandering.");
    }

    // Applica al QueenBeeAgent il comportamento coerente con lo stato corrente della regina.
    private void ApplyMovementFromCurrentState()
    {
        CacheQueenAgentReference();

        Debug.Log($"[QueenBee] {name} applying movement from current state. Sleeping: {isSleeping}, AgentFound: {queenBeeAgent != null}, CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}, MovementSyncPending: {movementSyncPending}");

        if (queenBeeAgent == null || isSleeping)
        {
            Debug.Log($"[QueenBee] {name} cannot apply movement. Agent null: {queenBeeAgent == null}, Sleeping: {isSleeping}");
            return;
        }

        if (!queenBeeAgent.IsReady)
        {
            Debug.Log($"[QueenBee] {name} cannot apply movement yet because QueenBeeAgent is not ready.");
            movementSyncPending = true;
            return;
        }

        if (currentAction != null && currentAction.GetActionType() == ActionType.Wandering)
        {
            Debug.Log($"[QueenBee] {name} commanding QueenBeeAgent to start wandering.");
            queenBeeAgent.StartWandering();
        }
        else if (currentAction != null && currentAction.HasDestination())
        {
            Debug.Log($"[QueenBee] {name} commanding QueenBeeAgent to go to destination {currentAction.GetDestination()}.");
            queenBeeAgent.SetDestination(currentAction.GetDestination());
        }
        else
        {
            Debug.Log($"[QueenBee] {name} commanding QueenBeeAgent to stay idle.");
            queenBeeAgent.SetIdle();
        }

        movementSyncPending = false;
    }

    // Restituisce una descrizione leggibile dello stato attuale del sonno della regina.
    private string GetSleepStatusText()
    {
        if (isSleeping)
            return $"Sto dormendo ancora per {sleepTicksRemaining} tick";

        int ticksUntilSleep = Mathf.Max(0, awakeDurationTicks - (TimeManager.Instance != null ? TimeManager.Instance.TotalTicks - lastWakeTick : 0));
        return $"Mi addormentero tra {ticksUntilSleep} tick";
    }

    // Aggiorna il pannello info quando la regina e selezionata.
    private void RefreshSelectedQueenInfoPanel()
    {
        if (!selected || BeeInfoPanelManager.Instance == null)
            return;

        BeeInfoPanelManager.Instance.ShowQueenBeeInfo(this);
    }

    // Recupera il riferimento al QueenBeeAgent se il prefab non lo aveva gia
    // in origine e lo spawner lo ha aggiunto a runtime dopo l'Awake della regina.
    private void CacheQueenAgentReference()
    {
        if (queenBeeAgent == null)
        {
            queenBeeAgent = GetComponent<QueenBeeAgent>();
            Debug.Log($"[QueenBee] {name} cached QueenBeeAgent reference. Found: {queenBeeAgent != null}");
        }
    }
}
