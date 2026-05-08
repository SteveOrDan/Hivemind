using Bees;
using UnityEngine;

// Gestisce il comportamento dell'ape regina.
// La regina:
// - e immortale
// - non mangia
// - quando e sveglia vaga per la maggior parte del tempo
// - ogni 3-24 tick da sveglia prepara una deposizione di larve
// - dorme per una durata randomica compresa fra gli estremi del sonno delle api normali
public class QueenBee : MonoBehaviour
{
    // Numero di tick che compongono una giornata completa in-game.
    private const int TicksPerDay = 24;

    // Distanza massima entro cui consideriamo la regina arrivata alla nursery.
    private const float NurseryArrivalTolerance = 0.03f;

    // Range in tick del sonno delle api normali, riusato per la regina.
    private const int MinSleepDurationTicks = 5;
    private const int MaxSleepDurationTicks = 12;

    // Range in tick che determina ogni quanto la regina depone larve quando e sveglia.
    private const int MinLayLarvaeIntervalTicks = 3;
    private const int MaxLayLarvaeIntervalTicks = 24;

    // Riferimento opzionale allo sprite della regina per feedback visivo del sonno.
    [SerializeField] private SpriteRenderer queenSpriteRenderer;

    // Colore usato mentre la regina dorme.
    [SerializeField] private Color sleepingColor = Color.black;

    // Colore usato per mostrare che la regina sta deponendo una larva.
    [SerializeField] private Color layingLarvaColor = Color.blue;

    // Posizione della nursery verso cui la regina si reca per deporre.
    [SerializeField] private Vector3 nurseryPosition = new Vector3(0.227039993f, 0.491290003f, 0f);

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
        ApplyMovementFromCurrentState();
    }

    // Sottoscrive la regina ai tick globali del gioco.
    private void OnEnable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed += HandleTickPassed;
    }

    // Rimuove la sottoscrizione ai tick per evitare callback su oggetti disattivati/distrutti.
    private void OnDisable()
    {
        if (TimeManager.Instance != null)
            TimeManager.Instance.OnTickPassed -= HandleTickPassed;

        if (selected)
            QueenBeeClickHandler.ClearSelection();
    }

    // Ritenta il sync del movimento finche l'agente navmesh non e pronto a ricevere l'ordine.
    private void Update()
    {
        CacheQueenAgentReference();

        // Il tragitto verso la nursery viene monitorato ogni frame cosi,
        // appena la regina e sufficientemente vicina, la fermiamo e la
        // portiamo esattamente sulla posizione di deposizione.
        if (isGoingToNurseryToLayLarva && HasReachedNursery())
        {
            ArriveAtNurseryAndStartLayLarvae();
            return;
        }

        if (!movementSyncPending)
            return;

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

            if (sleepTicksRemaining <= 0)
            {
                WakeUp(currentTick);
            }

            return;
        }

        if (isLayingLarva)
        {
            layLarvaTicksRemaining--;

            if (layLarvaTicksRemaining <= 0)
                FinishLayLarvae();

            return;
        }

        if (isGoingToNurseryToLayLarva)
            return;
        

        ticksUntilLayLarvae--;

        if (ticksUntilLayLarvae <= 0)
        {
            TryStartLayLarvaeFlow();
        }

        if (currentTick - lastWakeTick >= awakeDurationTicks)
            StartSleeping();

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
            $"  NurseryPosition: {nurseryPosition}\n" +
            "}";
    }

    // Fa entrare la regina nel sonno, fermando il wandering e il countdown delle larve.
    private void StartSleeping()
    {
        isSleeping = true;
        currentAction = null;
        sleepTicksRemaining = Random.Range(MinSleepDurationTicks, MaxSleepDurationTicks + 1);

        if (queenBeeAgent != null)
            queenBeeAgent.SetSleeping(true);

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = sleepingColor;

        movementSyncPending = false;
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
        ApplyMovementFromCurrentState();
    }

    // Avvia il flusso di deposizione se le scorte di cibo sono sufficienti.
    // Se il cibo non basta, il counter viene semplicemente resettato.
    private void TryStartLayLarvaeFlow()
    {
        float dailyConsumptionFood = BeeManager.Instance != null
            ? BeeManager.Instance.GetDailyFoodConsumptionRate()
            : 0f;

        float actualFood = ResourcesManager.Instance != null
            ? ResourcesManager.Instance.GetTotalResource(GameResource.Food)
            : 0;

        if (actualFood < dailyConsumptionFood * 2f)
        {
            ResetLayLarvaeCountdown();
            return;
        }

        isGoingToNurseryToLayLarva = true;
        currentAction = new BeeAction(ActionType.Fertilizing, nurseryPosition, 1);
        movementSyncPending = true;
        ApplyMovementFromCurrentState();
    }

    // Appena la regina arriva vicino alla nursery, la fermiamo,
    // la allineiamo esattamente alla posizione target e avviamo la deposizione.
    private void ArriveAtNurseryAndStartLayLarvae()
    {
        transform.position = nurseryPosition;

        if (queenBeeAgent != null)
            queenBeeAgent.SetIdle();

        isGoingToNurseryToLayLarva = false;
        isLayingLarva = true;
        layLarvaTicksRemaining = 1;
        currentAction = new BeeAction(ActionType.Fertilizing, nurseryPosition, 1);
        movementSyncPending = false;

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = layingLarvaColor;

        Debug.Log("La regina ha deposto una larva.");
    }

    // Conclude la deposizione, ripristina il colore e fa tornare la regina al wandering.
    private void FinishLayLarvae()
    {
        isLayingLarva = false;
        layLarvaTicksRemaining = 0;

        if (queenSpriteRenderer != null)
            queenSpriteRenderer.color = awakeColor;

        ResetLayLarvaeCountdown();
        SetCurrentActionToWandering();
        movementSyncPending = true;
        ApplyMovementFromCurrentState();
    }

    // Restituisce true se la regina e abbastanza vicina alla nursery da poter deporre.
    private bool HasReachedNursery()
    {
        return Vector3.Distance(transform.position, nurseryPosition) <= NurseryArrivalTolerance;
    }

    // Prepara il prossimo intervallo randomico di deposizione larve.
    private void ResetLayLarvaeCountdown()
    {
        ticksUntilLayLarvae = Random.Range(MinLayLarvaeIntervalTicks, MaxLayLarvaeIntervalTicks + 1);
    }

    // Sceglie la durata del prossimo sonno e ricava di conseguenza la fase di veglia.
    private void PrepareNextSleepCycle()
    {
        int nextSleepDurationTicks = Random.Range(MinSleepDurationTicks, MaxSleepDurationTicks + 1);
        awakeDurationTicks = TicksPerDay - nextSleepDurationTicks;
    }

    // Imposta formalmente la regina nello stato wandering.
    private void SetCurrentActionToWandering()
    {
        currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, 1);
    }

    // Applica al QueenBeeAgent il comportamento coerente con lo stato corrente della regina.
    private void ApplyMovementFromCurrentState()
    {
        CacheQueenAgentReference();

        if (queenBeeAgent == null || isSleeping)
            return;

        if (!queenBeeAgent.IsReady)
        {
            movementSyncPending = true;
            return;
        }

        if (currentAction != null && currentAction.GetActionType() == ActionType.Wandering)
            queenBeeAgent.StartWandering();
        else if (currentAction != null && currentAction.HasDestination())
            queenBeeAgent.SetDestination(currentAction.GetDestination());
        else
            queenBeeAgent.SetIdle();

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
            queenBeeAgent = GetComponent<QueenBeeAgent>();
    }
}
