using System.Collections.Generic;
using Bee.BeeState;
using EditSystem.NurseryEditMode;
using Unity.Netcode;
using UnityEngine;

// Gestisce il comportamento dell'ape regina.
// La regina:
// - e immortale
// - non mangia
// - quando e sveglia vaga per la maggior parte del tempo
// - ogni 6 minuti reali da sveglia prova a deporre una larva
// - dorme per una durata randomica compresa fra gli estremi del sonno delle api normali
namespace Bee
{
    public enum QueenVisualState
    {
        Awake,
        Sleeping,
        LayingLarva
    }

    public class QueenBee : NetworkBehaviour
    {
        private readonly NetworkVariable<QueenVisualState> _netVisualState = new();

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
        [SerializeField] private int layLarvaeIntervalTicksOverride;

        // Nursery attualmente assegnata alla regina per la deposizione in corso.
        private Nursery _assignedNursery;

        // ID del giocatore proprietario di questa regina (lato host, nel mondo
        // mergiato): la regina cerchera SOLO la nursery di questo proprietario
        // quando andra a deporre. Lasciato a UnassignedOwnerPlayerId quando la
        // regina vive in singleplayer / non e ancora stata tagged dall'host.
        // In quel caso la queen cade sul fallback "qualsiasi nursery disponibile".
        private ulong _ownerPlayerId = Nursery.UnassignedOwnerPlayerId;

        public ulong OwnerPlayerId => _ownerPlayerId;
        public bool HasOwner => _ownerPlayerId != Nursery.UnassignedOwnerPlayerId;

        // Chiamato dal BeeManager (o da HiveLoader) subito dopo lo spawn per
        // associare la regina al giocatore che l'ha portata nel mondo mergiato.
        public void SetOwnerPlayerId(ulong ownerPlayerId)
        {
            _ownerPlayerId = ownerPlayerId;
        }

        // Colore originale da ripristinare quando la regina si sveglia.
        private Color _awakeColor;

        // Numero di tick che la regina trascorre sveglia prima del prossimo sonno.
        private int _awakeDurationTicks;

        // Azione corrente della regina: quando e sveglia e quasi sempre wandering.
        private BeeAction _currentAction;

        // True se la regina e in viaggio verso la nursery per deporre.
        private bool _isGoingToNurseryToLayLarva;

        // True se la regina sta deponendo la larva ed e temporaneamente blu.
        private bool _isLayingLarva;

        // True se la regina e attualmente addormentata.
        private bool _isSleeping;

        // Tick dell'ultimo risveglio.
        private int _lastWakeTick;

        // Tick residui durante i quali la regina resta blu mentre depone.
        private int _layLarvaTicksRemaining;

        // True se esiste ancora un comando di movimento da applicare appena BeeAgent e pronto.
        private bool _movementSyncPending;

        // Controller di movimento/navmesh dedicato alla regina.
        private QueenBeeAgent _queenBeeAgent;

        // True se la regina e attualmente selezionata dal giocatore.
        private bool _selected;

        // Numero di tick di sonno da completare nel ciclo attuale.
        private int _sleepTicksRemaining;

        // Countdown in tick alla prossima deposizione larve.
        private int _ticksUntilLayLarvae;
        
        // Failsafe: if she can't reach the chosen nursery within this many ticks,
// abort the lay attempt so she doesn't get stuck and stop sleeping forever.
        [SerializeField] private int maxGoingToNurseryTicks = 8;
        private int _goingToNurseryTicks;
        private float _closestNurseryDistance;
        private const float NurseryProgressEpsilon = 0.01f;

        // Cacha i componenti locali e prepara i colori di awake/sleep.
        private void Awake()
        {
            CacheQueenAgentReference();

            if (queenSpriteRenderer == null)
                queenSpriteRenderer = GetComponent<SpriteRenderer>();

            if (queenSpriteRenderer != null)
                _awakeColor = queenSpriteRenderer.color;

            // Debug.Log($"[QueenBee] Awake on {name}. Agent found: {queenBeeAgent != null}. Nursery target: {GetNurserySourcePosition()}");
        }

        // Inizializza il ciclo iniziale della regina e la mette subito in wandering.
        private void Start()
        {
            CacheQueenAgentReference();

            var currentTick = TimeManager.Instance != null ? TimeManager.Instance.TotalTicks : 0;

            _lastWakeTick = currentTick;
            _isSleeping = false;
            _selected = false;
            _sleepTicksRemaining = 0;

            PrepareNextSleepCycle();
            ResetLayLarvaeCountdown();
            SetCurrentActionToWandering();
            _movementSyncPending = true;

            // Debug.Log($"[QueenBee] Start on {name}. CurrentTick: {currentTick}, AwakeDuration: {awakeDurationTicks}, TicksUntilLayLarvae: {ticksUntilLayLarvae}, CurrentAction: {currentAction}");

            ApplyMovementFromCurrentState();
        }

        // Ritenta il sync del movimento finche l'agente navmesh non e pronto a ricevere l'ordine.
        public override void OnNetworkSpawn()
        {
            _netVisualState.OnValueChanged += HandleNetVisualStateChanged;

            if (IsServer)
            {
                _netVisualState.Value = GetLocalVisualState();
                return;
            }

            // Solo il server simula la regina. Il client ha solo NetworkTransform
            // per la posizione, niente NavMeshAgent + QueenBeeAgent.
            var navAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (navAgent != null) navAgent.enabled = false;
            var queenAgent = GetComponent<QueenBeeAgent>();
            if (queenAgent != null) queenAgent.enabled = false;

            ApplyVisualState(_netVisualState.Value);
        }

        public override void OnNetworkDespawn()
        {
            _netVisualState.OnValueChanged -= HandleNetVisualStateChanged;
        }

        private QueenVisualState GetLocalVisualState()
        {
            if (_isSleeping) return QueenVisualState.Sleeping;
            if (_isLayingLarva) return QueenVisualState.LayingLarva;
            return QueenVisualState.Awake;
        }

        private void SetVisualState(QueenVisualState state)
        {
            if (queenSpriteRenderer != null)
                queenSpriteRenderer.color = GetVisualStateColor(state);

            if (IsSpawned && IsServer && _netVisualState.Value != state)
                _netVisualState.Value = state;
        }

        private void HandleNetVisualStateChanged(QueenVisualState prev, QueenVisualState now)
        {
            if (IsServer) return;
            ApplyVisualState(now);
        }

        private void ApplyVisualState(QueenVisualState state)
        {
            _isSleeping = state == QueenVisualState.Sleeping;
            _isLayingLarva = state == QueenVisualState.LayingLarva;

            if (queenSpriteRenderer != null)
                queenSpriteRenderer.color = GetVisualStateColor(state);

            if (_selected)
                RefreshSelectedQueenInfoPanel();
        }

        private Color GetVisualStateColor(QueenVisualState state)
        {
            return state switch
            {
                QueenVisualState.Sleeping => sleepingColor,
                QueenVisualState.LayingLarva => layingLarvaColor,
                _ => _awakeColor
            };
        }

        private void Update()
        {
            // Skip simulation on a connected client — see same comment in Bee.Update.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return;

            CacheQueenAgentReference();

            if (_isGoingToNurseryToLayLarva && HasReachedNursery())
            {
                // Debug.Log($"[QueenBee] {name} detected nursery arrival. Position: {transform.position}, Target2D: {GetNurseryWorldPosition()}");
                ArriveAtNurseryAndStartLayLarvae();
                return;
            }

            if (!_movementSyncPending)
                return;

            // Debug.Log($"[QueenBee] {name} retrying movement sync. CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}, Sleeping: {isSleeping}");
            ApplyMovementFromCurrentState();
        }

        // Sottoscrive la regina ai tick globali del gioco.
        private void OnEnable()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnTickPassed += HandleTickPassed;

            // Debug.Log($"[QueenBee] OnEnable on {name}. Subscribed to TimeManager: {TimeManager.Instance != null}");
        }

        // Rimuove la sottoscrizione ai tick per evitare callback su oggetti disattivati/distrutti.
        private void OnDisable()
        {
            if (TimeManager.Instance != null)
                TimeManager.Instance.OnTickPassed -= HandleTickPassed;

            if (_selected)
                QueenBeeClickHandler.ClearSelection();

            // Debug.Log($"[QueenBee] OnDisable on {name}.");
        }

        // Gestisce il loop principale della regina:
        // - se dorme, scala solo il sonno
        // - se e sveglia, scala il conto alla deposizione
        // - quando e ora di dormire, interrompe wandering e si addormenta
        private void HandleTickPassed(int currentTick)
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return;

            if (_isSleeping)
            {
                _sleepTicksRemaining--;
                // Debug.Log($"[QueenBee] {name} sleeping. Remaining sleep ticks: {sleepTicksRemaining}");

                if (_sleepTicksRemaining <= 0)
                {
                    Debug.Log("[Regina] La regina si e svegliata.");
                    WakeUp(currentTick);
                }

                return;
            }

            if (_isLayingLarva)
            {
                _layLarvaTicksRemaining--;
                // Debug.Log($"[QueenBee] {name} is laying larva. Remaining blue ticks: {layLarvaTicksRemaining}");

                if (_layLarvaTicksRemaining <= 0)
                    FinishLayLarvae();

                return;
            }

            if (_isGoingToNurseryToLayLarva)
            {
                if (_assignedNursery == null)
                {
                    AbortLayLarvaeFlow();
                    return;
                }

                var distance = GetNurseryDistance2D();
                if (distance < _closestNurseryDistance - NurseryProgressEpsilon)
                {
                    _closestNurseryDistance = distance;
                    _goingToNurseryTicks = 0;
                    return;
                }

                _goingToNurseryTicks++;
                if (_goingToNurseryTicks >= maxGoingToNurseryTicks)
                    AbortLayLarvaeFlow();
                return;
            }

            _ticksUntilLayLarvae--;
            // Debug.Log($"[QueenBee] {name} tick {currentTick}. TicksUntilLayLarvae after decrement: {ticksUntilLayLarvae}. Position: {transform.position}. CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}");

            if (_ticksUntilLayLarvae <= 0)
                // Debug.Log($"[QueenBee] {name} wants to lay larvae now. Counter expired at tick {currentTick}.");
                TryStartLayLarvaeFlow();

            if (currentTick - _lastWakeTick >= _awakeDurationTicks)
                // Debug.Log($"[QueenBee] {name} reached sleep threshold. CurrentTick: {currentTick}, LastWakeTick: {lastWakeTick}, AwakeDuration: {awakeDurationTicks}");
                StartSleeping();

            if (_selected)
                RefreshSelectedQueenInfoPanel();
        }

        // Restituisce se la regina e selezionata in questo momento.
        public bool IsSelected()
        {
            return _selected;
        }

        // Imposta lo stato di selezione della regina.
        public void SetSelected(bool isSelected)
        {
            _selected = isSelected;

            // Debug.Log($"[QueenBee] {name} selection changed. Selected: {selected}");

            if (_selected)
                RefreshSelectedQueenInfoPanel();
        }

        // Rappresentazione testuale della regina per il pannello info.
        public override string ToString()
        {
            return
                "QueenBee\n" +
                "{\n" +
                $"  Selected: {_selected}\n" +
                $"  IsSleeping: {_isSleeping}\n" +
                $"  SleepStatus: {GetSleepStatusText()}\n" +
                $"  CurrentAction: {(_currentAction != null ? _currentAction.ToString() : "None")}\n" +
                $"  TicksUntilLayLarvae: {_ticksUntilLayLarvae}\n" +
                $"  GoingToNursery: {_isGoingToNurseryToLayLarva}\n" +
                $"  IsLayingLarva: {_isLayingLarva}\n" +
                $"  NurseryPosition: {GetNurserySourcePosition()}\n" +
                $"  AssignedNurceryId: {(_assignedNursery != null ? _assignedNursery.Id.ToString() : "None")}\n" +
                "}";
        }

        // Restituisce le voci info della regina come coppie (etichetta, valore),
        // pronte per essere ripartite tra le colonne del BeeInfoPanelManager.
        public List<(string Label, string Value)> GetInfoEntries()
        {
            var nurseryPosition = GetNurserySourcePosition();
            return new List<(string Label, string Value)>
            {
                ("Selected", _selected.ToString()),
                ("IsSleeping", _isSleeping.ToString()),
                ("SleepStatus", GetSleepStatusText()),
                ("CurrentAction", _currentAction != null ? _currentAction.GetActionType().ToString() : "None"),
                ("TicksUntilLayLarvae", _ticksUntilLayLarvae.ToString()),
                ("GoingToNursery", _isGoingToNurseryToLayLarva.ToString()),
                ("IsLayingLarva", _isLayingLarva.ToString()),
                ("NurseryPosition", $"({nurseryPosition.x:F1}, {nurseryPosition.y:F1})"),
                ("AssignedNurseryId", _assignedNursery != null ? _assignedNursery.Id.ToString() : "None"),
                ("AwakeDurationTicks", _awakeDurationTicks.ToString()),
                ("SleepTicksRemaining", _sleepTicksRemaining.ToString()),
                ("LayLarvaTicksRemaining", _layLarvaTicksRemaining.ToString())
            };
        }

        // Fa entrare la regina nel sonno, fermando il wandering e il countdown delle larve.
        private void StartSleeping()
        {
            _isSleeping = true;
            _currentAction = null;
            _sleepTicksRemaining = Random.Range(MinSleepDurationHours, MaxSleepDurationHours + 1) * TicksPerGameHour;

            if (_queenBeeAgent != null)
                _queenBeeAgent.SetSleeping(true);

            SetVisualState(QueenVisualState.Sleeping);

            _movementSyncPending = false;

            Debug.Log("[Regina] La regina si e addormentata.");
        }

        // Risveglia la regina, prepara un nuovo ciclo awake/sleep e la rimette in wandering.
        private void WakeUp(int currentTick)
        {
            _isSleeping = false;
            _lastWakeTick = currentTick;

            PrepareNextSleepCycle();
            SetCurrentActionToWandering();

            if (_queenBeeAgent != null)
                _queenBeeAgent.SetSleeping(false);

            SetVisualState(QueenVisualState.Awake);

            _movementSyncPending = true;

            // Debug.Log($"[QueenBee] {name} wake-up complete. Tick: {currentTick}, AwakeDuration: {awakeDurationTicks}, CurrentAction: {currentAction}");

            ApplyMovementFromCurrentState();
        }

        // Avvia il flusso di deposizione se le scorte di cibo sono sufficienti e la nursery ha spazio.
        // Se una delle condizioni non e rispettata, il counter viene semplicemente resettato.
        private void TryStartLayLarvaeFlow()
        {
            var dailyConsumptionFood = BeeManager.Instance != null
                ? BeeManager.Instance.GetDailyFoodConsumptionRate()
                : 0f;

            var actualFood = ResourcesManager.Instance != null
                ? ResourcesManager.Instance.GetTotalResource(GameResource.Food)
                : 0;

            // Debug.Log($"[QueenBee] {name} checking larva-laying conditions. ActualFood: {actualFood}, RequiredFood: {dailyConsumptionFood * 2f}, DailyConsumptionFood: {dailyConsumptionFood}");

            if (actualFood < dailyConsumptionFood * 2f)
            {
                // Debug.Log($"[QueenBee] {name} cannot lay larvae: not enough food. Resetting lay countdown.");
                ResetLayLarvaeCountdown();
                return;
            }

            // La regina cerca una nursery del SUO giocatore. Se non e mai stata
            // taggata (caso single-player o regina pre-merge) cade sul "qualsiasi
            // nursery disponibile" cosi non si blocca mai per un dato mancante.
            var availableNurcery = NurseriesManager.Instance == null
                ? null
                : HasOwner
                    ? NurseriesManager.Instance.GetFirstAvailableNurseryFor(_ownerPlayerId)
                    : NurseriesManager.Instance.GetFirstAvailableNursery();

            if (availableNurcery == null)
            {
                // Debug.Log($"[QueenBee] {name} cannot lay larvae: no nursery has free slots. Resetting lay countdown.");
                ResetLayLarvaeCountdown();
                return;
            }

            _assignedNursery = availableNurcery;
            _isGoingToNurseryToLayLarva = true;
            _goingToNurseryTicks = 0;
            _closestNurseryDistance = GetNurseryDistance2D();
            var nurseryWorldPosition = GetNurseryWorldPosition();
            _currentAction = new BeeAction(ActionType.Fertilizing, nurseryWorldPosition, LegacyTickMultiplier);
            _movementSyncPending = true;

            Debug.Log("[Regina] La regina va a deporre.");

            ApplyMovementFromCurrentState();
        }

        // Appena la regina arriva vicino alla nursery, la fermiamo,
        // la allineiamo esattamente alla posizione target e avviamo la deposizione.
        private void ArriveAtNurseryAndStartLayLarvae()
        {
            var nurseryWorldPosition = GetNurseryWorldPosition();
            // Debug.Log($"[QueenBee] {name} arrived near nursery. Snapping from {transform.position} to {nurseryWorldPosition} and starting larva laying.");
            if (_queenBeeAgent != null)
                // A velocita elevate il NavMeshAgent puo continuare la frenata per qualche frame:
                // facciamo quindi uno snap/warp esplicito prima di entrare in idle.
                _queenBeeAgent.SnapToPositionAndIdle(nurseryWorldPosition);
            else
                transform.position = nurseryWorldPosition;

            _isGoingToNurseryToLayLarva = false;
            _goingToNurseryTicks = 0;
            _isLayingLarva = true;
            _layLarvaTicksRemaining = LegacyTickMultiplier;
            _currentAction = new BeeAction(ActionType.Fertilizing, nurseryWorldPosition, LegacyTickMultiplier);
            _movementSyncPending = false;

            SetVisualState(QueenVisualState.LayingLarva);

            if (_assignedNursery != null)
                _assignedNursery.TryCreateLarva();

            Debug.Log("[Regina] La regina ha iniziato a deporre una larva.");
        }

        // Conclude la deposizione, ripristina il colore e fa tornare la regina al wandering.
        private void FinishLayLarvae()
        {
            _isLayingLarva = false;
            _layLarvaTicksRemaining = 0;
            _assignedNursery = null;

            SetVisualState(QueenVisualState.Awake);

            ResetLayLarvaeCountdown();
            SetCurrentActionToWandering();
            _movementSyncPending = true;

            Debug.Log("[Regina] La regina ha finito di deporre.");

            ApplyMovementFromCurrentState();
        }

        // Restituisce true se la regina e abbastanza vicina alla nursery da poter deporre.
        // Il confronto viene fatto solo sul piano XY, perche la regina si muove con z fissata
        // sul piano 2D mentre la nursery serializzata puo avere uno z diverso.
        private bool HasReachedNursery()
        {
            var distance = GetNurseryDistance2D();
            var hasReached = distance <= NurseryArrivalTolerance;

            if (hasReached)
            {
                // Debug.Log($"[QueenBee] {name} reached nursery tolerance. Distance: {distance}, Tolerance: {NurseryArrivalTolerance}");
            }

            return hasReached;
        }

        // Restituisce la posizione della nursery riallineata al piano z attuale della regina,
        // cosi il target di movimento e il controllo di arrivo ragionano sullo stesso piano 2D.
        private Vector3 GetNurseryWorldPosition()
        {
            var sourcePosition = GetNurserySourcePosition();
            return new Vector3(sourcePosition.x, sourcePosition.y, transform.position.z);
        }

        // Restituisce la posizione sorgente della nursery, privilegiando la Nurcery reale se assegnata.
        private Vector3 GetNurserySourcePosition()
        {
            return _assignedNursery != null ? _assignedNursery.transform.position : Vector3.zero;
        }

        // Calcola la distanza 2D tra regina e nursery ignorando la differenza sull'asse z.
        private float GetNurseryDistance2D()
        {
            var queenPosition2D = new Vector2(transform.position.x, transform.position.y);
            var sourcePosition = GetNurserySourcePosition();
            var nurseryPosition2D = new Vector2(sourcePosition.x, sourcePosition.y);
            return Vector2.Distance(queenPosition2D, nurseryPosition2D);
        }

        // Reimposta il countdown fisso della prossima deposizione.
        private void ResetLayLarvaeCountdown()
        {
            _ticksUntilLayLarvae = layLarvaeIntervalTicksOverride > 0
                ? layLarvaeIntervalTicksOverride
                : LayLarvaeIntervalTicks;
            // Debug.Log($"[QueenBee] {name} reset lay-larvae countdown to {ticksUntilLayLarvae} tick.");
        }

        // Sceglie la durata del prossimo sonno e ricava di conseguenza la fase di veglia.
        private void PrepareNextSleepCycle()
        {
            var nextSleepDurationTicks =
                Random.Range(MinSleepDurationHours, MaxSleepDurationHours + 1) * TicksPerGameHour;
            _awakeDurationTicks = TicksPerDay - nextSleepDurationTicks;
            // Debug.Log($"[QueenBee] {name} prepared next sleep cycle. SleepDuration: {nextSleepDurationTicks}, AwakeDuration: {awakeDurationTicks}");
        }

        // Imposta formalmente la regina nello stato wandering.
        private void SetCurrentActionToWandering()
        {
            _currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
            // Debug.Log($"[QueenBee] {name} set current action to wandering.");
        }

        // Applica al QueenBeeAgent il comportamento coerente con lo stato corrente della regina.
        private void ApplyMovementFromCurrentState()
        {
            CacheQueenAgentReference();

            // Debug.Log($"[QueenBee] {name} applying movement from current state. Sleeping: {isSleeping}, AgentFound: {queenBeeAgent != null}, CurrentAction: {(currentAction != null ? currentAction.ToString() : "None")}, MovementSyncPending: {movementSyncPending}");

            if (_queenBeeAgent == null || _isSleeping)
                // Debug.Log($"[QueenBee] {name} cannot apply movement. Agent null: {queenBeeAgent == null}, Sleeping: {isSleeping}");
                return;

            if (!_queenBeeAgent.IsReady)
            {
                // Debug.Log($"[QueenBee] {name} cannot apply movement yet because QueenBeeAgent is not ready.");
                _movementSyncPending = true;
                return;
            }

            if (_currentAction != null && _currentAction.GetActionType() == ActionType.Wandering)
                // Debug.Log($"[QueenBee] {name} commanding QueenBeeAgent to start wandering.");
                _queenBeeAgent.StartWandering();
            else if (_currentAction != null && _currentAction.HasDestination())
                // Debug.Log($"[QueenBee] {name} commanding QueenBeeAgent to go to destination {currentAction.GetDestination()}.");
                _queenBeeAgent.SetDestination(_currentAction.GetDestination());
            else
                // Debug.Log($"[QueenBee] {name} commanding QueenBeeAgent to stay idle.");
                _queenBeeAgent.SetIdle();

            _movementSyncPending = false;
        }

        // Restituisce una descrizione leggibile dello stato attuale del sonno della regina.
        private string GetSleepStatusText()
        {
            if (_isSleeping)
                return $"Sto dormendo ancora per {_sleepTicksRemaining} tick";

            var ticksUntilSleep = Mathf.Max(0,
                _awakeDurationTicks -
                (TimeManager.Instance != null ? TimeManager.Instance.TotalTicks - _lastWakeTick : 0));
            return $"Mi addormentero tra {ticksUntilSleep} tick";
        }

        // Aggiorna il pannello info quando la regina e selezionata.
        private void RefreshSelectedQueenInfoPanel()
        {
            if (!_selected || BeeInfoPanelManager.Instance == null)
                return;

            BeeInfoPanelManager.Instance.ShowQueenBeeInfo(this);
        }

        // Recupera il riferimento al QueenBeeAgent se il prefab non lo aveva gia
        // in origine e lo spawner lo ha aggiunto a runtime dopo l'Awake della regina.
        private void CacheQueenAgentReference()
        {
            if (_queenBeeAgent == null) _queenBeeAgent = GetComponent<QueenBeeAgent>();
            // Debug.Log($"[QueenBee] {name} cached QueenBeeAgent reference. Found: {queenBeeAgent != null}");
        }
        
        private void AbortLayLarvaeFlow()
        {
            _isGoingToNurseryToLayLarva = false;
            _goingToNurseryTicks = 0;
            _assignedNursery = null;

            ResetLayLarvaeCountdown();
            SetCurrentActionToWandering();
            _movementSyncPending = true;

            Debug.Log("[Regina] Nursery irraggiungibile: annullo la deposizione e torno a vagare.");

            ApplyMovementFromCurrentState();
        }
    }
}