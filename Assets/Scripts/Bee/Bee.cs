using System.Collections.Generic;
using Bee.BeeState;
using Bee.Species;
using EditSystem.NurseryEditMode;
using EditSystem.WorkbenchEditMode;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

// Gestisce stats, bisogni, ciclo di vita e azioni di una singola ape.
namespace Bee
{
    public class Bee : NetworkBehaviour
    {
        public string beeName = "Unknown bee name";
        public const ulong UnassignedOwnerPlayerId = ulong.MaxValue;
        
        // Stats
        private float _lifeSpan;
        public float LifeSpan => _lifeSpan;
        
        private float _aggression;
        public float Aggression => _aggression;
        
        private float _luck;
        public float Luck => _luck;
        
        private float _movementSpeed;
        public float MovementSpeed => _movementSpeed;
        
        private float _resourceGathering;
        public float ResourceGathering => _resourceGathering;
        
        private float _energy;
        public float Energy => _energy;
        
        private float _hunger;
        public float Hunger => _hunger;
        
        private float _size;
        public float Size => _size;
        
        private float _workSpeed;
        public float WorkSpeed => _workSpeed;
        
        private float _sweetness;
        public float Sweetness => _sweetness;
        
        //Networked Preferites
        private readonly NetworkVariable<bool> _netIsFavourite = new();
        private bool _localFavouriteFallback;
        public bool IsFavourite => IsSpawned ? _netIsFavourite.Value : _localFavouriteFallback;
        
        private const int TicksPerGameHour = 6;
        private const int HoursPerDay = 24;
        private const int TicksPerDay = HoursPerDay * TicksPerGameHour;
        private const float ActionDestinationTolerance = 0.1f;
        private const float ArrivalTolerance = 0.25f;
        private const int MaxTicksWithoutLarvaProgress = 12;
        private const float LarvaProgressEpsilon = 0.01f;
        private float _closestLarvaDistance;
        private int _ticksWithoutLarvaProgress;
        private const int LegacyTickMultiplier = TicksPerGameHour;

        [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;

        // Tre SpriteRenderer figli che compongono visivamente l'ape. Ognuno
        // riceve a runtime lo sprite della specie genica corrispondente:
        //   headSpriteRenderer    <-  _species[0].headSprite
        //   bodySpriteRenderer    <-  _species[1].bodySprite
        //   stingerSpriteRenderer <-  _species[2].stingerSprite
        // Devono essere assegnati nel prefab via Inspector. Se uno di questi
        // resta null l'ape semplicemente non mostra quella parte; non rompe
        // nulla. Il vecchio beeSpriteRenderer continua a funzionare per
        // sorting order e fallback di colore.
        [Header("Body Parts")]
        [SerializeField] private SpriteRenderer headSpriteRenderer;
        [SerializeField] private SpriteRenderer bodySpriteRenderer;
        [SerializeField] private SpriteRenderer stingerSpriteRenderer;
        
        [Header("Body Animation")]
        [SerializeField] private Animator bodyAnimator;     // the Animator on the Body child
        private AnimatorOverrideController _bodyOverride;

        [SerializeField] private Color sleepingColor = Color.black;
        [SerializeField] private Color fertilizingLarvaColor = new(1f, 0.5f, 0.05f, 1f);
        [SerializeField] private Color fertilizingLarvaGlowColor = new(1f, 0.75f, 0.2f, 1f);
        [SerializeField] private Color workingAtBenchColor = new(0.3f, 0.85f, 0.35f, 1f);
        private int _actionProgress;
        

        private int _amountToEat;

        // Workbench reale riservata per la prossima/attuale azione di lavoro dell'ape.
        private Workbench _assignedBeeWorkbench;

        // Riferimento alla larva che questa ape sta raggiungendo/fecondando.
        private Larva _assignedLarva;
        private Color _awakeColor;
        private int _awakeDurationTicks;
        private BeeAgent _beeAgent;
        private BeeAction _currentAction;
        private int _defaultSortingOrder;
        private bool _hasAppliedMovementAction;
        private bool _hasLoggedWorkbenchArrival;

        // True durante il breve stato di fecondazione, dopo l'arrivo sulla larva.
        private bool _isFertilizingLarva;

        // True mentre l'ape sta fisicamente andando verso la larva scelta dal ministero.
        private bool _isGoingToLarvaToFertilize;
        private bool _isSleeping;

        // True mentre l'ape sta lavorando ferma sulla workbench assegnata.
        private bool _isWorkingAtBench;
        
        // Emote mostrata accanto alla testa (mangia / vuole covare / lavora).
        // Il server la imposta, i client la leggono e la mostrano.
        private readonly NetworkVariable<int> _netEmote = new();
        public BeeEmoteType CurrentEmote => (BeeEmoteType)_netEmote.Value;
        private float _eatEmoteTimer;

        // Cooldown che limita la fertilizzazione a una sola volta al giorno in-game.
        private int _larvaFertilizationCooldownTicks;

        // Durata residua del breve stato visivo/di gameplay in cui l'ape e viola.
        private int _larvaFertilizationTicksRemaining;
        private ActionType _lastAppliedMovementActionType;
        private Vector3 _lastAppliedMovementDestination;
        private bool _lastAppliedMovementHadDestination;
        private int _lastMealTick;
        private int _lastWakeTick;

        private float _movementPlaneZ;
        private bool _movementSyncPending;
        private readonly List<BeeAction> _pendingActions = new();
        private bool _selected;
        private int _sleepDurationTicks;
        private int _sleepTicksRemaining;
        private BeeSpecies[] _species;
        private int _tickLife;
        private int _ticksBetweenMeals;

        // ─── Stato network-syncato ────────────────────────────────────────
        // Solo i campi che i client devono VEDERE finiscono qua. La simulazione
        // (hunger, energy, sleep ticks, ecc.) gira solo sul server; i client
        // non hanno bisogno di sapere i valori intermedi e quei campi restano
        // locali al server. Cio che il client deve vedere e:
        //   - la posizione (gestita da NetworkTransform, non da questo script)
        //   - l'azione corrente e la coda (per il pannello + il toolbar)
        //   - il progresso/durata dell'azione corrente (per la barra esagonale)
        //   - la specie (per il rendering dei tratti)
        //   - lo stato di sonno (per il visual dormiente)
        //   - l'owner (per il filtraggio "regina trova nursery propria" e
        //     comandi cross-player)
        private readonly NetworkVariable<BeeActionData> _netCurrentAction = new(BeeActionData.Empty);
        private readonly NetworkList<BeeActionData> _netPendingActions = new();
        private readonly NetworkVariable<int> _netActionProgress = new();
        private readonly NetworkVariable<int> _netActionDuration = new();
        private readonly NetworkVariable<bool> _netIsSleeping = new();
        private readonly NetworkVariable<int> _netHeadSpecies = new();
        private readonly NetworkVariable<int> _netBodySpecies = new();
        private readonly NetworkVariable<int> _netStingerSpecies = new();
        private readonly NetworkVariable<ulong> _netOwnerPlayerId = new(ulong.MaxValue);
        private readonly NetworkVariable<BeeStatsData> _netStats = new();
        private readonly NetworkVariable<FixedString64Bytes> _netName = new();
        private readonly NetworkVariable<int> _netTickLife = new();
        private readonly NetworkVariable<int> _netLastWakeTick = new();
        private readonly NetworkVariable<int> _netSleepTicksRemaining = new();

        // Cached navmesh components — disabled on client (only host simulates).
        private UnityEngine.AI.NavMeshAgent _navAgent;
        private MonoBehaviour _beeMovement;

        public ulong OwnerPlayerId => _netOwnerPlayerId.Value;

        public override void OnNetworkSpawn()
        {
            CacheNetworkRelevantComponents();

            // Sul client: spegni tutto cio che fa simulazione/AI. NetworkTransform
            // gestisce la posizione; il resto sara mirroring puro dai NetworkVariable.
            if (!IsServer)
            {
                if (_navAgent != null) _navAgent.enabled = false;
                if (_beeMovement != null) _beeMovement.enabled = false;
                // BeeAgent ha il proprio Update() che chiama BeeMovement /
                // NavMeshAgent. Senza disabilitarlo, ogni frame fa eccezioni
                // perche il NavMeshAgent del client e off.
                if (_beeAgent != null) _beeAgent.enabled = false;
            }

            _netCurrentAction.OnValueChanged += HandleNetCurrentActionChanged;
            _netPendingActions.OnListChanged += HandleNetPendingActionsChanged;
            _netActionProgress.OnValueChanged += HandleNetActionProgressChanged;
            _netActionDuration.OnValueChanged += HandleNetActionDurationChanged;
            _netIsSleeping.OnValueChanged += HandleNetIsSleepingChanged;
            _netHeadSpecies.OnValueChanged += HandleNetSpeciesChanged;
            _netBodySpecies.OnValueChanged += HandleNetSpeciesChanged;
            _netStingerSpecies.OnValueChanged += HandleNetStingerSpeciesChanged;
            _netIsFavourite.OnValueChanged += HandleNetFavouriteChanged;
            _netStats.OnValueChanged += HandleNetStatsChanged;
            _netName.OnValueChanged += HandleNetNameChanged;
            _netTickLife.OnValueChanged += HandleNetTickLifeChanged;
            _netLastWakeTick.OnValueChanged += HandleNetLastWakeTickChanged;
            _netSleepTicksRemaining.OnValueChanged += HandleNetSleepTicksRemainingChanged;

            if (IsServer)
            {
                _netName.Value = new FixedString64Bytes(beeName);
                PushStatsToNetwork();
            }

            // Initial pickup on client (NetworkVariable.OnValueChanged is NOT
            // called for the initial sync — same gotcha we hit with TimeManager).
            if (!IsServer)
                ApplyAllNetStateToLocal();
        }

        public override void OnNetworkDespawn()
        {
            _netCurrentAction.OnValueChanged -= HandleNetCurrentActionChanged;
            _netPendingActions.OnListChanged -= HandleNetPendingActionsChanged;
            _netActionProgress.OnValueChanged -= HandleNetActionProgressChanged;
            _netActionDuration.OnValueChanged -= HandleNetActionDurationChanged;
            _netIsSleeping.OnValueChanged -= HandleNetIsSleepingChanged;
            _netHeadSpecies.OnValueChanged -= HandleNetSpeciesChanged;
            _netBodySpecies.OnValueChanged -= HandleNetSpeciesChanged;
            _netStingerSpecies.OnValueChanged -= HandleNetStingerSpeciesChanged;
            _netIsFavourite.OnValueChanged -= HandleNetFavouriteChanged;
            _netStats.OnValueChanged -= HandleNetStatsChanged;
            _netName.OnValueChanged -= HandleNetNameChanged;
            _netTickLife.OnValueChanged -= HandleNetTickLifeChanged;
            _netLastWakeTick.OnValueChanged -= HandleNetLastWakeTickChanged;
            _netSleepTicksRemaining.OnValueChanged -= HandleNetSleepTicksRemainingChanged;
        }

        private void CacheNetworkRelevantComponents()
        {
            _navAgent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            // BeeMovement is in another namespace — fetch as MonoBehaviour to disable.
            _beeMovement = GetComponent("BeeMovement") as MonoBehaviour;
            if (_beeMovement == null)
            {
                foreach (var mb in GetComponents<MonoBehaviour>())
                    if (mb != null && mb.GetType().Name == "BeeMovement")
                    {
                        _beeMovement = mb;
                        break;
                    }
            }
        }

        // ─── Server -> Network: push local state once per frame ────────
        // Called at the end of Update on the server. Cheap: each comparison
        // is O(1) and NetworkVariable.Value setter is a no-op if unchanged.
        private void PushLocalStateToNetwork()
        {
            if (!IsServer || !IsSpawned) return;

            var currentData = BeeActionData.From(_currentAction);
            if (!_netCurrentAction.Value.Equals(currentData))
                _netCurrentAction.Value = currentData;

            SyncPendingActionsToNetworkList();

            if (_netActionProgress.Value != _actionProgress)
                _netActionProgress.Value = _actionProgress;

            var duration = _currentAction != null ? _currentAction.GetDuration() : 0;
            if (_netActionDuration.Value != duration)
                _netActionDuration.Value = duration;

            if (_netIsSleeping.Value != _isSleeping)
                _netIsSleeping.Value = _isSleeping;

            PushStatsToNetwork();
        }

        private void PushStatsToNetwork()
        {
            if (!IsServer || !IsSpawned) return;

            var stats = GetStatsData();
            if (!_netStats.Value.Equals(stats))
                _netStats.Value = stats;

            if (_netTickLife.Value != _tickLife)
                _netTickLife.Value = _tickLife;

            if (_netLastWakeTick.Value != _lastWakeTick)
                _netLastWakeTick.Value = _lastWakeTick;

            if (_netSleepTicksRemaining.Value != _sleepTicksRemaining)
                _netSleepTicksRemaining.Value = _sleepTicksRemaining;
        }

        public int TickLife => _tickLife;

        public BeeStatsData GetStatsData()
        {
            return new BeeStatsData
            {
                lifeSpan = _lifeSpan,
                aggression = _aggression,
                luck = _luck,
                movementSpeed = _movementSpeed,
                resourceGathering = _resourceGathering,
                energy = _energy,
                hunger = _hunger,
                size = _size,
                workSpeed = _workSpeed,
                sweetness = _sweetness,
                amountToEat = _amountToEat
            };
        }

        private void ApplyStatsData(BeeStatsData stats)
        {
            _lifeSpan = stats.lifeSpan;
            _aggression = stats.aggression;
            _luck = stats.luck;
            _movementSpeed = stats.movementSpeed;
            _resourceGathering = stats.resourceGathering;
            _energy = stats.energy;
            _hunger = stats.hunger;
            _size = stats.size;
            _workSpeed = stats.workSpeed;
            _sweetness = stats.sweetness;
            _amountToEat = stats.amountToEat;

            _ticksBetweenMeals = CalculateTicksBetweenMeals();
            _sleepDurationTicks = CalculateSleepDurationTicks();
            _awakeDurationTicks = TicksPerDay - _sleepDurationTicks;
        }

        public void ApplySavedState(BeeStatsData stats, int tickLife, string savedName, bool favourite)
        {
            ApplyStatsData(stats);

            if (tickLife > 0)
                _tickLife = tickLife;

            if (!string.IsNullOrEmpty(savedName))
                SetBeeName(savedName);

            LoadFavouriteState(favourite);
            PushStatsToNetwork();
        }

        public void SetBeeName(string value)
        {
            beeName = value;

            if (IsSpawned && IsServer)
                _netName.Value = new FixedString64Bytes(value);
        }

        private void HandleNetStatsChanged(BeeStatsData prev, BeeStatsData now)
        {
            if (IsServer) return;
            ApplyStatsData(now);
            RefreshSelectedBeeInfoPanelIfVisible();
        }

        private void HandleNetNameChanged(FixedString64Bytes prev, FixedString64Bytes now)
        {
            if (IsServer) return;
            ApplyNetName();
            RefreshSelectedBeeInfoPanelIfVisible();
        }

        private void ApplyNetName()
        {
            if (_netName.Value.Length > 0)
                beeName = _netName.Value.ToString();
        }

        private void HandleNetTickLifeChanged(int prev, int now)
        {
            if (IsServer) return;
            _tickLife = now;
        }

        private void HandleNetLastWakeTickChanged(int prev, int now)
        {
            if (IsServer) return;
            _lastWakeTick = now;
        }

        private void HandleNetSleepTicksRemainingChanged(int prev, int now)
        {
            if (IsServer) return;
            _sleepTicksRemaining = now;
        }

        // Rebuilds _netPendingActions from _pendingActions if they differ.
        private void SyncPendingActionsToNetworkList()
        {
            var localCount = _pendingActions.Count;
            var netCount = _netPendingActions.Count;

            // Fast-path: same length and entry-by-entry equal -> nothing to do.
            if (localCount == netCount)
            {
                var anyDiff = false;
                for (var i = 0; i < localCount; i++)
                {
                    var d = BeeActionData.From(_pendingActions[i]);
                    if (!_netPendingActions[i].Equals(d))
                    {
                        anyDiff = true;
                        break;
                    }
                }

                if (!anyDiff) return;
            }

            // Rebuild — for prototype scale (≤4 queued) the cost is trivial.
            _netPendingActions.Clear();
            if (_pendingActions != null)
                for (var i = 0; i < _pendingActions.Count; i++)
                    _netPendingActions.Add(BeeActionData.From(_pendingActions[i]));
        }

        // ─── Network -> Local: mirror NV values onto local fields on client ─
        // The existing UI code (BeeInfoPanelManager, action visuals, etc.) reads
        // from _currentAction / _pendingActions / _actionProgress / _isSleeping.
        // We keep those reads unchanged by mirroring NV -> local on the client.
        private void HandleNetCurrentActionChanged(BeeActionData prev, BeeActionData now)
        {
            if (IsServer) return; // server owns the local field directly
            _currentAction = now.ToBeeAction();
            RefreshSelectedBeeInfoPanelIfVisible();
        }

        private void HandleNetPendingActionsChanged(NetworkListEvent<BeeActionData> _)
        {
            if (IsServer) return;
            _pendingActions.Clear();
            for (var i = 0; i < _netPendingActions.Count; i++)
                _pendingActions.Add(_netPendingActions[i].ToBeeAction());
            RefreshSelectedBeeInfoPanelIfVisible();
        }

        private void HandleNetActionProgressChanged(int prev, int now)
        {
            if (IsServer) return;
            _actionProgress = now;
            RefreshSelectedBeeInfoPanelIfVisible();
        }

        private void HandleNetActionDurationChanged(int prev, int now)
        {
            if (IsServer) return;
            RefreshSelectedBeeInfoPanelIfVisible();
        }

        private void HandleNetIsSleepingChanged(bool prev, bool now)
        {
            if (IsServer) return;
            _isSleeping = now;
            UpdateSleepStateVisuals(now);
        }

        private void HandleNetSpeciesChanged(int prev, int now)
        {
            // Re-init local stats when species genes arrive on client.
            if (IsServer) return;
            TryApplySpeciesFromNetwork();
        }

        private void HandleNetStingerSpeciesChanged(int prev, int now)
        {
            if (IsServer) return;
            TryApplySpeciesFromNetwork();
        }

        private void TryApplySpeciesFromNetwork()
        {
            // Wait until we have all three genes before initializing locally.
            // (NV updates arrive independently; this is a cheap idempotent retry.)
            var head = (BeeSpecies)_netHeadSpecies.Value;
            var body = (BeeSpecies)_netBodySpecies.Value;
            var stinger = (BeeSpecies)_netStingerSpecies.Value;
            _species = new[] { head, body, stinger };
            ApplySpeciesSprites();
        }

        private void ApplyAllNetStateToLocal()
        {
            _currentAction = _netCurrentAction.Value.ToBeeAction();
            _pendingActions.Clear();
            for (var i = 0; i < _netPendingActions.Count; i++)
                _pendingActions.Add(_netPendingActions[i].ToBeeAction());
            _actionProgress = _netActionProgress.Value;
            _isSleeping = _netIsSleeping.Value;
            _tickLife = _netTickLife.Value;
            _lastWakeTick = _netLastWakeTick.Value;
            _sleepTicksRemaining = _netSleepTicksRemaining.Value;
            ApplyStatsData(_netStats.Value);
            ApplyNetName();
            TryApplySpeciesFromNetwork();
            UpdateSleepStateVisuals(_isSleeping);
        }

        private void RefreshSelectedBeeInfoPanelIfVisible()
        {
            // Each peer has its own selection; only the peer that selected this
            // bee needs the panel refresh.
            if (!_selected) return;
            if (BeeInfoPanelManager.Instance == null) return;
            BeeInfoPanelManager.Instance.ShowBeeInfo(this);
            BeeInfoPanelManager.Instance.UpdateActionVisuals(
                _currentAction,
                _pendingActions,
                _currentAction != null ? _currentAction.GetDuration() : _netActionDuration.Value,
                _actionProgress);
        }

        // ─── Cross-peer commands (ServerRpc) ──────────────────────────────
        // Any client can ask the server to queue a workbench action on this bee.
        // The workbench is identified by its world position — workbenches are
        // local-only objects (not NetworkObjects) but they're deterministic across
        // peers because every peer rebuilds them from the same HiveData.
        public void RequestQueueWorkbenchAt(Vector3 workbenchWorldPosition)
        {
            if (!IsSpawned)
            {
                // Single-player fallback: do it locally as before.
                var local = FindWorkbenchAtPosition(workbenchWorldPosition);
                if (local != null) TryQueueWorkbenchAction(local);
                return;
            }

            if (IsServer)
            {
                var local = FindWorkbenchAtPosition(workbenchWorldPosition);
                if (local != null) TryQueueWorkbenchAction(local);
                return;
            }

            RequestQueueWorkbenchAtServerRpc(workbenchWorldPosition);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestQueueWorkbenchAtServerRpc(Vector3 workbenchWorldPosition)
        {
            var workbench = FindWorkbenchAtPosition(workbenchWorldPosition);
            if (workbench == null)
            {
                Debug.LogWarning($"[Bee.ServerRpc] No workbench near {workbenchWorldPosition} on server.");
                return;
            }
            TryQueueWorkbenchAction(workbench);
        }

        private Workbench FindWorkbenchAtPosition(Vector3 worldPos, float tolerance = 0.5f)
        {
            // Workbenches aren't networked; iterate the live scene. List is small.
            var all = FindObjectsByType<Workbench>(FindObjectsSortMode.None);
            Workbench best = null;
            var bestDist = tolerance;
            for (var i = 0; i < all.Length; i++)
            {
                var d = Vector3.Distance(all[i].transform.position, worldPos);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = all[i];
                }
            }
            return best;
        }

        // Called by HiveLoader / spawner on the server right after Spawn() so
        // every peer's local Bee initializes its stats from the synced species.
        public void SetSpeciesNetworked(BeeSpecies head, BeeSpecies body, BeeSpecies stinger)
        {
            if (!IsServer) return;
            _netHeadSpecies.Value = (int)head;
            _netBodySpecies.Value = (int)body;
            _netStingerSpecies.Value = (int)stinger;
            // Server also initializes immediately (NV writes don't fire OnValueChanged on the same frame for self).
            Initialize(head, body, stinger);
            PushStatsToNetwork();
        }
        
        private void HandleNetFavouriteChanged(bool prev, bool now)
        {
            RefreshFavouriteButtonIfSelected();
        }

        private void RefreshFavouriteButtonIfSelected()
        {
            if (!_selected || BeeInfoPanelManager.Instance == null) return;
            BeeInfoPanelManager.Instance.ShowBeeInfo(this);
        }

        public void SetOwnerPlayerId(ulong ownerId)
        {
            if (!IsServer) return;
            _netOwnerPlayerId.Value = ownerId;
        }
        

        // True se questa ape appartiene al giocatore locale (single-player => true).
        public bool IsOwnedByLocalPlayer()
        {
            if (!IsSpawned) return true; //singleplayer
            return OwnerPlayerId == NetworkManager.LocalClientId;
        }

        //Regola: non puoi marcare api di un altro giocatore.
        public bool CanLocalPlayerFavourite()
        {
            if (!IsSpawned) return true;                          // single-player
            if (OwnerPlayerId == UnassignedOwnerPlayerId)         // ape neutra (es. debug)
                return IsServer;                                  // la gestisce l'host
            return OwnerPlayerId == NetworkManager.LocalClientId; // solo il proprietario
        }

        // Controllo autoritativo lato server: il client 'clientId' puo' modificare
        // i preferiti di questa ape?
        private bool CanClientFavourite(ulong clientId)
        {
            if (OwnerPlayerId == UnassignedOwnerPlayerId)
                return IsServer && clientId == NetworkManager.LocalClientId; // solo l'host
            return clientId == OwnerPlayerId;
        }

        // Punto d'ingresso chiamato dal bottone stella del pannello UI.
        public void RequestToggleFavourite()
        {
            var desired = !IsFavourite;

            // Single-player / non ancora in rete: toggle locale immediato.
            if (!IsSpawned)
            {
                _localFavouriteFallback = desired;
                RefreshFavouriteButtonIfSelected();
                return;
            }

            // Blocco lato client: non inviare nemmeno la richiesta se l'ape non e'
            // nostra.
            if (!CanLocalPlayerFavourite())
            {
                Debug.LogWarning("[Bee] Non puoi mettere tra i preferiti un'ape di un altro giocatore.");
                return;
            }

            if (IsServer)
            {
                _netIsFavourite.Value = desired;
                return;
            }

            RequestSetFavouriteServerRpc(desired);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RequestSetFavouriteServerRpc(bool value, RpcParams rpcParams = default)
        {
            var sender = rpcParams.Receive.SenderClientId;
            if (!CanClientFavourite(sender))
            {
                Debug.LogWarning(
                    $"[Bee.ServerRpc] Il client {sender} ha tentato di modificare i preferiti di " +
                    $"un'ape che non possiede (owner={OwnerPlayerId}). Richiesta ignorata.");
                return;
            }

            _netIsFavourite.Value = value;
        }

        // Seed dello stato di preferito dal salvataggio. 
        public void LoadFavouriteState(bool value)
        {
            if (IsSpawned && IsServer)
                _netIsFavourite.Value = value;
            else
                _localFavouriteFallback = value;
        }

        private void Awake()
        {
            _beeAgent = GetComponent<BeeAgent>();
            _movementPlaneZ = transform.position.z;

            _awakeColor = Color.white;
            _defaultSortingOrder = 0;

            if (stingerSpriteRenderer != null)
                _defaultSortingOrder = stingerSpriteRenderer.sortingOrder;
        }

        // Pubblichiamo lo stato sulla rete UNA volta per frame (sul server). I
        // NetworkVariable hanno gia un setter idempotente quindi le invariate
        // costano zero. Tenere questa unica chiamata in LateUpdate, alla fine
        // del frame di simulazione, garantisce che qualsiasi mutazione di
        // _currentAction / _pendingActions / _actionProgress / _isSleeping fatta
        // in Update venga propagata ai client senza dover toccare ogni singolo
        // sito di mutazione.
        private void LateUpdate()
        {
            if (IsSpawned && IsServer)
                PushLocalStateToNetwork();
        }

        private void Update()
        {
            // Skip simulation if we're a connected client (whether this Bee
            // was network-spawned or just locally Instantiated). Two reasons:
            //   - On a properly network-spawned bee, the server alone runs
            //     simulation; the client mirrors via NetworkVariable handlers.
            //   - On an orphan local bee that exists *because* BeeManager
            //     spawned it before networking started, simulating would
            //     produce ghost movement that the host doesn't know about.
            // Using NetworkManager.IsListening rather than IsSpawned catches
            // both cases.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return;
            
            UpdateEmote();
            
            // While fighting the hornet, BeeCombat drives this bee. Skip normal AI.
            if (CombatOverride)
                return;

            UpdateFertilizationVisuals();

            if (_isGoingToLarvaToFertilize)
            {
                if (_assignedLarva == null)
                {
                    CancelLarvaFertilizationFlow();
                }
                else if (HasReachedAssignedLarva())
                {
                    ArriveAtLarvaAndStartFertilization();
                    return;
                }
            }

            if (!_isWorkingAtBench &&
                _assignedBeeWorkbench != null &&
                _currentAction != null &&
                _currentAction.GetActionType() == ActionType.WorkingAtBench &&
                CanProgressCurrentAction())
                BeginWorkbenchWork();

            if (!_isWorkingAtBench &&
                _assignedBeeWorkbench != null &&
                _currentAction != null &&
                _currentAction.GetActionType() == ActionType.WorkingAtBench &&
                !_hasLoggedWorkbenchArrival &&
                CanProgressCurrentAction())
            {
                _hasLoggedWorkbenchArrival = true;
                Debug.Log("[Ape] Un'ape ha raggiunto la workbench. Il lavoro non parte ancora automaticamente.");
            }

            if (!_movementSyncPending)
                return;

            SyncMovementWithCurrentAction();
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

            if (_selected)
                BeeClickHandler.ClearSelection();

            ReleaseAllWorkbenchReservations();
        }

        public void Initialize(BeeSpecies head, BeeSpecies body, BeeSpecies stinger)
        {
            _species = new[] { head, body, stinger };

            GenerateRandomStats();
            // Debug.Log(ToString());
            ApplySpeciesModifiers();
            ApplySpeciesSprites();

            _tickLife = CalculateLifeTicks();
            _ticksBetweenMeals = CalculateTicksBetweenMeals();
            _sleepDurationTicks = CalculateSleepDurationTicks();
            _awakeDurationTicks = TicksPerDay - _sleepDurationTicks;

            var currentTick = TimeManager.Instance != null ? TimeManager.Instance.TotalTicks : 0;
            _lastMealTick = currentTick;
            _lastWakeTick = currentTick;
            _sleepTicksRemaining = 0;
            _isSleeping = false;
            _selected = false;
            _actionProgress = 0;
            _currentAction = null;
            _pendingActions.Clear();
            _larvaFertilizationCooldownTicks = 0;
            _assignedLarva = null;
            _isGoingToLarvaToFertilize = false;
            _isFertilizingLarva = false;
            _larvaFertilizationTicksRemaining = 0;
            EnsureFallbackWanderingAction();
            _hasAppliedMovementAction = false;
            _movementSyncPending = true;

            // SyncMovementWithCurrentAction eventually pokes NavMeshAgent /
            // BeeMovement, which are both disabled on the client (we turn
            // them off in OnNetworkSpawn). Only run this on the server (or
            // in pure single-player when there's no network at all). The
            // client gets its position from NetworkTransform and its action
            // state from the NetworkVariables, so it doesn't need to drive
            // the agent itself.
            var hasNetwork = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (!hasNetwork || NetworkManager.Singleton.IsServer)
                SyncMovementWithCurrentAction();

            // Debug.Log(ToString());
        }

        private void GenerateRandomStats()
        {
            _lifeSpan = Random.Range(2.5f, 8.5f);
            _hunger = Random.Range(3f, 7.5f);
            _movementSpeed = Random.Range(3.75f, 8f);
            _size = Random.Range(3.5f, 6.5f);
            _energy = Random.Range(3.75f, 6.25f);
            _resourceGathering = Random.Range(2.5f, 7f);
            _workSpeed = Random.Range(4f, 7f);
            _aggression = Random.Range(3f, 7f);
            _sweetness = Random.Range(2f, 7f);
            _luck = Random.Range(0f, 10f);
        }

        private void ApplySpeciesModifiers()
        {
            if (speciesRegistry == null)
            {
                Debug.LogError("BeeSpeciesRegistryScrObj non assegnato alla Bee.");
                return;
            }

            var lockedStats = new HashSet<string>();
            var uniqueSpecies = new HashSet<BeeSpecies>(_species);
            var totalAmountToEat = 0f;
            var validSpeciesCount = 0;

            speciesRegistry.Init();

            foreach (var currentSpecies in uniqueSpecies)
            {
                var speciesDefinition = speciesRegistry.Get(currentSpecies);

                if (speciesDefinition == null)
                {
                    Debug.LogWarning("Definizione specie non trovata nel registry: " + currentSpecies);
                    continue;
                }

                totalAmountToEat += speciesDefinition.amountToEat;
                validSpeciesCount++;

                if (currentSpecies == BeeSpecies.HoneyBee)
                    continue;

                ApplyStatModifier(speciesDefinition.lifeSpan, "LifeSpan", ref _lifeSpan, lockedStats);
                ApplyStatModifier(speciesDefinition.hunger, "Hunger", ref _hunger, lockedStats);
                ApplyStatModifier(speciesDefinition.speed, "Speed", ref _movementSpeed, lockedStats);
                ApplyStatModifier(speciesDefinition.size, "Size", ref _size, lockedStats);
                ApplyStatModifier(speciesDefinition.energy, "Energy", ref _energy, lockedStats);
                ApplyStatModifier(speciesDefinition.resourceGathering, "ResourceGathering", ref _resourceGathering,
                    lockedStats);
                ApplyStatModifier(speciesDefinition.workSpeed, "WorkSpeed", ref _workSpeed, lockedStats);
                ApplyStatModifier(speciesDefinition.agression, "Agression", ref _aggression, lockedStats);
                ApplyStatModifier(speciesDefinition.sweetness, "Sweetness", ref _sweetness, lockedStats);
                ApplyStatModifier(speciesDefinition.luck, "Luck", ref _luck, lockedStats);
            }

            _amountToEat = validSpeciesCount > 0
                ? Mathf.RoundToInt(totalAmountToEat / validSpeciesCount)
                : 0;
        }

        private void ApplyStatModifier(BeeSpeciesStatModifier statModifier, string statName, ref float statValue,
            HashSet<string> lockedStats)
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
            var speciesText = _species == null || _species.Length == 0
                ? "None"
                : string.Join(", ", _species);

            return
                $"  Species: {speciesText}\n" +
                $"  LifeSpan: {_lifeSpan:F2}\n" +
                $"  Hunger: {_hunger:F2}\n" +
                $"  MovementSpeed: {_movementSpeed:F2}\n" +
                $"  Size: {_size:F2}\n" +
                $"  Energy: {_energy:F2}\n" +
                $"  ResourceGathering: {_resourceGathering:F2}\n" +
                $"  WorkSpeed: {_workSpeed:F2}\n" +
                $"  Agression: {_aggression:F2}\n" +
                $"  Sweetness: {_sweetness:F2}\n" +
                $"  Luck: {_luck:F2}\n" +
                $"  AmountToEat: {_amountToEat}\n" +
                $"  TickLife: {_tickLife}\n" +
                $"  SleepDurationTicks: {_sleepDurationTicks}\n" +
                $"  IsSleeping: {_isSleeping}\n" +
                $"  Selected: {_selected}\n" +
                $"  LarvaFertilizationCooldownTicks: {_larvaFertilizationCooldownTicks}\n" +
                $"  AssignedLarva: {(_assignedLarva != null ? _assignedLarva.name : "None")}\n" +
                $"  AssignedWorkbench: {(_assignedBeeWorkbench != null ? _assignedBeeWorkbench.name : "None")}\n" +
                $"  IsGoingToLarvaToFertilize: {_isGoingToLarvaToFertilize}\n" +
                $"  IsFertilizingLarva: {_isFertilizingLarva}\n" +
                $"  SleepStatus: {GetSleepStatusText()}\n" +
                $"  CurrentAction: {(_currentAction != null ? _currentAction.ToString() : "None")}\n" +
                $"  PendingActionsCount: {_pendingActions.Count}";
        }

        public bool IsSelected()
        {
            return _selected;
        }

        public int GetAmountToEat()
        {
            return _amountToEat;
        }

        public int GetTicksBetweenMeals()
        {
            return _ticksBetweenMeals;
        }

        public BeeSpecies[] GetSpeciesGenes()
        {
            return _species != null ? (BeeSpecies[])_species.Clone() : new BeeSpecies[0];
        }

        // ── Combat (Hornet event) ─────────────────────────────────────────

        // While true, BeeCombat owns this bee's movement and the normal AI
        // (wander / actions / tick simulation) is suspended so it doesn't fight
        // the combat behaviour. Set by BeeCombat on the server.
        public bool CombatOverride { get; set; }

        public void ResumeAfterCombat()
        {
            CombatOverride = false;
            _hasAppliedMovementAction = false;

            if (_isSleeping)
            {
                if (_beeAgent != null)
                {
                    _beeAgent.SetIdle();
                    _beeAgent.SetSleeping(true);
                }

                _movementSyncPending = false;
                return;
            }

            if (_isFertilizingLarva)
            {
                FinishLarvaFertilization();
                return;
            }

            if (_isGoingToLarvaToFertilize)
            {
                if (_assignedLarva == null)
                {
                    CancelLarvaFertilizationFlow();
                    return;
                }

                _ticksWithoutLarvaProgress = 0;
                _closestLarvaDistance = GetDistance2D(transform.position, _assignedLarva.transform.position);
                _movementSyncPending = true;
                return;
            }

            if (_isWorkingAtBench)
            {
                _isWorkingAtBench = false;
                _hasLoggedWorkbenchArrival = false;
                _actionProgress = 0;
                SetBeeColor(Color.white);

                if (_assignedBeeWorkbench != null)
                {
                    _currentAction = new BeeAction(
                        ActionType.WorkingAtBench,
                        _assignedBeeWorkbench.GetInteractionWorldPosition(transform.position.z),
                        _assignedBeeWorkbench.GetDefaultWorkTime(),
                        _assignedBeeWorkbench);
                }
                else
                {
                    _currentAction = null;
                    EnsureFallbackWanderingAction();
                }
            }

            _movementSyncPending = true;
        }

        // True solo se l'ape ha tutti e tre i tratti genetici (Head/Body/Stinger) inizializzati.
        // Permette al pannello info di sapere se puo mostrare l'header con le tre body part.
        public bool HasSpeciesGenes()
        {
            return _species != null && _species.Length >= 3;
        }

        // Specie associata alla testa dell'ape (primo gene della sequenza head/body/stinger).
        public BeeSpecies GetHeadSpecies()
        {
            return _species != null && _species.Length > 0 ? _species[0] : BeeSpecies.HoneyBee;
        }

        // Specie associata al corpo dell'ape (secondo gene della sequenza).
        public BeeSpecies GetBodySpecies()
        {
            return _species != null && _species.Length > 1 ? _species[1] : BeeSpecies.HoneyBee;
        }

        // Specie associata al pungiglione dell'ape (terzo gene della sequenza).
        public BeeSpecies GetStingerSpecies()
        {
            return _species != null && _species.Length > 2 ? _species[2] : BeeSpecies.HoneyBee;
        }

        // Restituisce tutte le voci info dell'ape come coppie (etichetta, valore).
        // Pensata per essere ripartita su piu colonne dal BeeInfoPanelManager,
        // separata dall'header con le tre body part che vive sopra il pannello.
        public List<(string Label, string Value)> GetInfoEntries()
        {
            return new List<(string Label, string Value)>
            {
                ("LifeSpan", _lifeSpan.ToString("F2")),
                ("Hunger", _hunger.ToString("F2")),
                ("MovementSpeed", _movementSpeed.ToString("F2")),
                ("Size", _size.ToString("F2")),
                ("Energy", _energy.ToString("F2")),
                ("ResourceGathering", _resourceGathering.ToString("F2")),
                ("WorkSpeed", _workSpeed.ToString("F2")),
                ("Agression", _aggression.ToString("F2")),
                ("Sweetness", _sweetness.ToString("F2")),
                ("Luck", _luck.ToString("F2")),
                ("AmountToEat", _amountToEat.ToString()),
                ("TickLife", _tickLife.ToString()),
                ("SleepDurationTicks", _sleepDurationTicks.ToString()),
                ("IsSleeping", _isSleeping.ToString()),
                ("Selected", _selected.ToString()),
                ("LarvaCooldownTicks", _larvaFertilizationCooldownTicks.ToString()),
                ("AssignedLarva", _assignedLarva != null ? _assignedLarva.name : "None"),
                ("AssignedWorkbench", _assignedBeeWorkbench != null ? _assignedBeeWorkbench.name : "None"),
                ("GoingToLarva", _isGoingToLarvaToFertilize.ToString()),
                ("FertilizingLarva", _isFertilizingLarva.ToString()),
                ("SleepStatus", GetSleepStatusText()),
                ("CurrentAction", _currentAction != null ? _currentAction.GetActionType().ToString() : "None"),
                ("PendingActions", _pendingActions.Count.ToString())
            };
        }

        // Restituisce solo le specie uniche possedute dall'ape.
        // Se la genetica e HoneyBee, HoneyBee, HoneyBee restituisce solo HoneyBee una volta.
        public List<BeeSpecies> GetDistinctSpeciesGenes()
        {
            var distinctGenes = new List<BeeSpecies>();
            if (_species == null)
                return distinctGenes;

            var uniqueSpecies = new HashSet<BeeSpecies>(_species);
            distinctGenes.AddRange(uniqueSpecies);
            return distinctGenes;
        }

        public float GetDailyFoodConsumption()
        {
            if (_ticksBetweenMeals <= 0)
                return 0f;

            return _amountToEat * ((float)TicksPerDay / _ticksBetweenMeals);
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

            _pendingActions.Add(new BeeAction(
                ActionType.WorkingAtBench,
                workbench.GetInteractionWorldPosition(transform.position.z),
                workbench.GetDefaultWorkTime(),
                workbench
            ));

            Debug.Log("[Ape] Un'ape ha messo in coda un lavoro alla workbench.");

            if (_selected)
                RefreshSelectedBeeInfoPanel();

            return true;
        }

        public bool UpdateBeeAgendaInPause(BeeAction newAction)
        {
            if (newAction == null)
                return false;

            _pendingActions.Add(newAction);

            if (_selected)
                RefreshSelectedBeeInfoPanel();

            return true;
        }

        public bool UpdateBeeAgendaInPause(Workbench workbench)
        {
            return TryQueueWorkbenchAction(workbench);
        }

        public void SetSelected(bool isSelected)
        {
            _selected = isSelected;

            if (_selected)
            {
                EnsureFallbackWanderingAction();
                RefreshSelectedBeeInfoPanel();
            }
        }

        public float GetStat(string statName)
        {
            switch (statName)
            {
                case "LifeSpan": return _lifeSpan;
                case "Hunger": return _hunger;
                case "Speed": return _movementSpeed;
                case "Size": return _size;
                case "Energy": return _energy;
                case "ResourceGathering": return _resourceGathering;
                case "WorkSpeed": return _workSpeed;
                case "Agression": return _aggression;
                case "Sweetness": return _sweetness;
                case "Luck": return _luck;
                default:
                    Debug.LogWarning("Stat non trovata: " + statName);
                    return 0f;
            }
        }

        private void HandleTickPassed(int currentTick)
        {
            // Solo il server simula. I client ricevono lo stato finale via
            // NetworkVariable / NetworkList. Senza questa guard il client
            // chiama BeeAgent → NavMeshAgent disabilitato → exception per
            // ogni tick (SetDestination, GetRemainingDistance, ecc.).
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return;

            // Paused while this bee is fighting the hornet.
            if (CombatOverride)
                return;
            
            if (_larvaFertilizationCooldownTicks > 0)
                _larvaFertilizationCooldownTicks--;

            _tickLife--;
            if (_tickLife <= 0)
            {
                Die();
                return;
            }

            if (_isFertilizingLarva)
            {
                _larvaFertilizationTicksRemaining--;

                if (_currentAction != null)
                    _actionProgress = Mathf.Clamp(_currentAction.GetDuration() - _larvaFertilizationTicksRemaining, 0,
                        _currentAction.GetDuration());

                if (_larvaFertilizationTicksRemaining <= 0)
                    FinishLarvaFertilization();

                if (_selected)
                    RefreshSelectedBeeInfoPanel();
                return;
            }

            if (_isWorkingAtBench)
            {
                UpdateCurrentAction();

                if (_selected)
                    RefreshSelectedBeeInfoPanel();
                return;
            }

            if (_isGoingToLarvaToFertilize)
            {
                UpdateLarvaTravelTimeout();

                if (_selected)
                    RefreshSelectedBeeInfoPanel();
                return;
            }

            EnsureFallbackWanderingAction();

            if (_isSleeping)
            {
                _sleepTicksRemaining--;

                if (_currentAction != null && _currentAction.GetActionType() == ActionType.Sleeping)
                    _actionProgress = Mathf.Clamp(_currentAction.GetDuration() - _sleepTicksRemaining, 0,
                        _currentAction.GetDuration());

                if (_sleepTicksRemaining <= 0)
                {
                    _isSleeping = false;
                    _lastWakeTick = currentTick;
                    UpdateSleepStateVisuals(false);
                    _currentAction = null;
                    _actionProgress = 0;
                    _movementSyncPending = true;
                    Debug.Log("[Ape] Un'ape si e svegliata.");
                }
                else
                {
                    // Debug.Log("Sto dormendo ancora per " + sleepTicksRemaining + " tick");
                    if (_selected)
                        RefreshSelectedBeeInfoPanel();
                    return;
                }
            }

            var shouldBeSleeping = currentTick - _lastWakeTick >= _awakeDurationTicks;

            if (currentTick - _lastMealTick >= _ticksBetweenMeals)
            {
                Eat();
                if (shouldBeSleeping)
                    ApplySleepPenalty();
                return;
            }

            if (shouldBeSleeping) TryQueueSleepAction();

            TryQueueLarvaFertilizationAction();

            UpdateCurrentAction();
            SyncMovementWithCurrentAction();

            if (_selected)
                RefreshSelectedBeeInfoPanel();
        }
        
        private void UpdateEmote()
        {
            if (!IsServer) return;

            if (_eatEmoteTimer > 0f) _eatEmoteTimer -= Time.deltaTime;

            BeeEmoteType emote;
            if (CombatOverride) emote = BeeEmoteType.None;
            else if (_isSleeping) emote = BeeEmoteType.Sleeping;
            else if (_isWorkingAtBench) emote = BeeEmoteType.Workbench;
            else if (_isGoingToLarvaToFertilize || _isFertilizingLarva) emote = BeeEmoteType.Breeding;
            else if (_eatEmoteTimer > 0f) emote = BeeEmoteType.Eating;
            else emote = BeeEmoteType.None;

            if (_netEmote.Value != (int)emote) _netEmote.Value = (int)emote;
        }

        private void Eat()
        {
            if (ResourcesManager.Instance.Consume(GameResource.Food, 0)) // TODO: switch back to _amountToEat
            {
                if (TimeManager.Instance != null)
                {
                    _lastMealTick = TimeManager.Instance.TotalTicks;
                    Debug.Log("[Ape] Un'ape ha mangiato.");
                }
                _eatEmoteTimer = 1.5f;
            }
            else
            {
                _hunger = Mathf.Max(3f, _hunger - 0.1f);
                _ticksBetweenMeals = CalculateTicksBetweenMeals();
            }
        }

        private int CalculateTicksBetweenMeals()
        {
            if (_hunger >= 5f)
            {
                var t = Mathf.InverseLerp(5f, 7.5f, _hunger);
                return Mathf.RoundToInt(Mathf.Lerp(1f, 2f, t) * TicksPerDay);
            }

            var lowT = Mathf.InverseLerp(3f, 5f, _hunger);
            return Mathf.RoundToInt(Mathf.Lerp(0.5f, 1f, lowT) * TicksPerDay);
        }

        private int CalculateSleepDurationTicks()
        {
            var t = Mathf.InverseLerp(3.75f, 6.25f, _energy);
            var sleepHours = Mathf.Lerp(5f, 12f, t);
            return Mathf.RoundToInt(sleepHours * TicksPerGameHour);
        }

        private int CalculateLifeTicks()
        {
            var t = Mathf.InverseLerp(2.5f, 8.5f, _lifeSpan);
            var daysToLive = Mathf.Lerp(15f, 35f, t);
            return Mathf.RoundToInt(daysToLive * TicksPerDay);
        }

        private void StartSleeping()
        {
            _isSleeping = true;
            UpdateSleepStateVisuals(true);
        }

        private void StartSleepingAction(int durationTicks)
        {
            _isSleeping = true;
            _sleepTicksRemaining = durationTicks;
            UpdateSleepStateVisuals(true);
            Debug.Log("[Ape] Un'ape si e addormentata.");
        }

        private void ApplySleepPenalty()
        {
            _energy = Mathf.Min(6.25f, _energy + 0.1f);
            _sleepDurationTicks = CalculateSleepDurationTicks();
            _awakeDurationTicks = TicksPerDay - _sleepDurationTicks;
        }

        private void Die()
        {
            Destroy(gameObject);
        }

        // Pesca dal registry uno sprite per gene specie. Robusto a campi
        // mancanti: se il registry e' null, se un gene non ha definizione, o
        // se una definizione non ha lo sprite per quel body part, semplicemente
        // non tocca quel renderer (lascia lo sprite che il prefab aveva, se
        // ce n'era uno). Sicuro da chiamare ogni volta che cambia la specie,
        // sia sul server sia sul client (purely visual, no NavMeshAgent).
        private void ApplySpeciesSprites()
        {
            if (speciesRegistry == null) return;
            if (_species == null || _species.Length < 3) return;

            speciesRegistry.Init();

            var headDef = speciesRegistry.Get(_species[0]);
            var bodyDef = speciesRegistry.Get(_species[1]);
            var stingerDef = speciesRegistry.Get(_species[2]);

            if (headSpriteRenderer != null && headDef != null && headDef.headSprite != null)
                headSpriteRenderer.sprite = headDef.headSprite;
            ApplyBody(bodyDef);
            if (stingerSpriteRenderer != null && stingerDef != null && stingerDef.stingerSprite != null)
                stingerSpriteRenderer.sprite = stingerDef.stingerSprite;
        }

        private void UpdateSleepStateVisuals(bool sleeping)
        {
            // BeeAgent.SetSleeping eventually calls BeeMovement.Stop which
            // hits NavMeshAgent.ResetPath. On the client the NavMeshAgent
            // is disabled (we turn it off in OnNetworkSpawn), so we must
            // only drive the agent state from the server. The visual color
            // change is safe on both sides and is what the client wants to
            // see when _netIsSleeping flips.
            var hasNetwork = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            var isLocalServer = !hasNetwork || NetworkManager.Singleton.IsServer;

            if (isLocalServer && _beeAgent != null)
                _beeAgent.SetSleeping(sleeping);

            // Tinta ogni renderer presente. beeSpriteRenderer e' opzionale
            // (legacy), i tre body parts sono il setup nuovo. Cambia colore
            // ovunque sia non-null, cosi sia il vecchio prefab a singolo
            // sprite sia il nuovo prefab a tre body parts si comportano
            // visivamente uguale.
            SetBeeColor(sleeping ? sleepingColor : Color.white);
        }

        private void UpdateFertilizationVisuals()
        {
            if (!_isFertilizingLarva)
                return;

            var glowT = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            var color = Color.Lerp(fertilizingLarvaColor, fertilizingLarvaGlowColor, glowT);
            SetBeeColor(color);
        }

        // Prova a mettere in coda la fertilizzazione di una larva usando una probabilita
        // che cresce con la dolcezza dell'ape. Non interrompe l'azione corrente.
        private void TryQueueLarvaFertilizationAction()
        {
            if (_larvaFertilizationCooldownTicks > 0 || _isGoingToLarvaToFertilize || _isFertilizingLarva || _isSleeping)
                return;

            if (HasQueuedOrActiveFertilizationAction())
                return;

            var triggerChance = GetLarvaFertilizationTriggerChance();
            if (Random.value > triggerChance)
                return;

            TryStartLarvaFertilizationFlow();
        }

        // Chiede al ministero una larva e aggiunge la fertilizzazione in coda.
        // L'ape iniziera davvero a raggiungere la larva solo quando questa azione entrera in currentAction.
        public bool TryStartLarvaFertilizationFlow()
        {
            if (_larvaFertilizationCooldownTicks > 0 || _isGoingToLarvaToFertilize || _isFertilizingLarva || _isSleeping)
                return false;

            if (HasQueuedOrActiveFertilizationAction())
                return false;

            if (NurseriesManager.Instance == null)
                return false;

            var larvaToFertilize = NurseriesManager.Instance.GetRandomLarvaToFertilize();
            if (larvaToFertilize == null)
                return false;

            _assignedLarva = larvaToFertilize;
            _pendingActions.Add(new BeeAction(ActionType.Fertilizing,
                GetLarvaWorldPositionOnMovementPlane(larvaToFertilize), TicksPerGameHour));
            Debug.Log("[Ape] Un'ape va a fertilizzare una larva.");

            if (_selected)
                RefreshSelectedBeeInfoPanel();

            return true;
        }

        private void ArriveAtLarvaAndStartFertilization()
        {
            var larvaWorldPosition = GetAssignedLarvaWorldPosition();

            if (_beeAgent != null)
                _beeAgent.SnapToPositionAndIdle(larvaWorldPosition);
            else
                transform.position = larvaWorldPosition;

            _isGoingToLarvaToFertilize = false;
            _isFertilizingLarva = true;
            _larvaFertilizationTicksRemaining = TicksPerGameHour;
            _currentAction = new BeeAction(ActionType.Fertilizing, larvaWorldPosition, TicksPerGameHour);
            _actionProgress = 0;
            _movementSyncPending = false;

            SetBeeColor(fertilizingLarvaColor);

            var larvaSpriteRenderer = _assignedLarva != null
                ? _assignedLarva.GetComponent<SpriteRenderer>()
                : null;

            var baseOrder = larvaSpriteRenderer != null
                ? larvaSpriteRenderer.sortingOrder + 1
                : _defaultSortingOrder + 1;

            SetBeeSortingOrder(baseOrder);

            Debug.Log("[Ape] Un'ape ha iniziato a fertilizzare una larva.");
            FertilizeAssignedLarva();
        }

        private void FertilizeAssignedLarva()
        {
            if (_assignedLarva == null)
                return;

            _assignedLarva.ReceiveSpeciesGenes(GetSpeciesGenes());
            _larvaFertilizationCooldownTicks = TicksPerDay;
        }

        private void FinishLarvaFertilization()
        {
            _isFertilizingLarva = false;
            _larvaFertilizationTicksRemaining = 0;
            _assignedLarva = null;

            SetBeeColor(Color.white);
            SetBeeSortingOrder(_defaultSortingOrder);

            _currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
            _actionProgress = 0;
            _movementSyncPending = true;
            SyncMovementWithCurrentAction();

            Debug.Log("[Ape] Un'ape ha finito di fertilizzare una larva.");

            if (_selected)
                RefreshSelectedBeeInfoPanel();
        }

        private void CancelLarvaFertilizationFlow()
        {
            _assignedLarva = null;
            _isGoingToLarvaToFertilize = false;
            _isFertilizingLarva = false;
            _larvaFertilizationTicksRemaining = 0;

            SetBeeColor(Color.white);
            SetBeeSortingOrder(_defaultSortingOrder);

            if (_currentAction != null && _currentAction.GetActionType() == ActionType.Fertilizing)
                _currentAction = null;

            EnsureFallbackWanderingAction();
            _actionProgress = 0;
            _movementSyncPending = true;
        }

        private Vector3 GetAssignedLarvaWorldPosition()
        {
            if (_assignedLarva == null)
                return transform.position;

            return GetLarvaWorldPositionOnMovementPlane(_assignedLarva);
        }

        private Vector3 GetLarvaWorldPositionOnMovementPlane(Larva larva)
        {
            if (larva == null)
                return transform.position;

            var larvaPosition = larva.transform.position;
            return new Vector3(larvaPosition.x, larvaPosition.y, _movementPlaneZ);
        }

        private bool HasReachedAssignedLarva()
        {
            if (_assignedLarva == null)
                return false;

            var currentPosition2D = new Vector2(transform.position.x, transform.position.y);
            var larvaPosition2D = new Vector2(_assignedLarva.transform.position.x, _assignedLarva.transform.position.y);
            return Vector2.Distance(currentPosition2D, larvaPosition2D) <= ArrivalTolerance;
        }

        private void UpdateCurrentAction()
        {
            if (_currentAction != null && !_isSleeping && !_isGoingToLarvaToFertilize && !_isFertilizingLarva &&
                CanProgressCurrentAction())
                _actionProgress++;

            if (_currentAction != null && _actionProgress >= _currentAction.GetDuration())
            {
                CompleteCurrentAction();
                _currentAction = null;
                _actionProgress = 0;
            }

            if (_currentAction == null)
            {
                if (_pendingActions.Count > 0)
                {
                    _currentAction = _pendingActions[0];
                    _pendingActions.RemoveAt(0);

                    if (_currentAction.GetActionType() == ActionType.Sleeping)
                    {
                        StartSleepingAction(_currentAction.GetDuration());
                    }
                    else if (_currentAction.GetActionType() == ActionType.Fertilizing && _assignedLarva != null)
                    {
                        _isGoingToLarvaToFertilize = true;
                        _ticksWithoutLarvaProgress = 0;
                        _closestLarvaDistance = GetDistance2D(transform.position, _assignedLarva.transform.position);
                        _currentAction = new BeeAction(ActionType.Fertilizing, GetAssignedLarvaWorldPosition(),
                            TicksPerGameHour);
                    }
                    else if (_currentAction.GetActionType() == ActionType.WorkingAtBench)
                    {
                        var workbench = _currentAction.Workbench;

                        if (workbench == null || !workbench.TryReserveSlot(this))
                        {
                            Debug.Log("[Ape] La workbench in coda non e piu disponibile.");
                            _currentAction = null;
                            _actionProgress = 0;
                            return;
                        }

                        Debug.Log("[Ape] Un'azione di lavoro e diventata l'azione corrente.");
                        _assignedBeeWorkbench = workbench;
                        _hasLoggedWorkbenchArrival = false;
                        _currentAction = new BeeAction(
                            ActionType.WorkingAtBench,
                            workbench.GetInteractionWorldPosition(transform.position.z),
                            workbench.GetDefaultWorkTime(),
                            workbench
                        );
                    }
                }
                else
                {
                    _currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
                }

                _actionProgress = 0;
                _movementSyncPending = true;
            }
        }

        private void BeginWorkbenchWork()
        {
            if (_assignedBeeWorkbench == null || _currentAction == null)
                return;

            var defaultWorkTicks = _assignedBeeWorkbench.GetDefaultWorkTime();
            var effectiveWorkTicks = CalculateEffectiveWorkbenchDuration(defaultWorkTicks);

            _currentAction = new BeeAction(
                ActionType.WorkingAtBench,
                Vector3.zero,
                effectiveWorkTicks,
                _assignedBeeWorkbench
            );

            _actionProgress = 0;
            _isWorkingAtBench = true;
            _hasLoggedWorkbenchArrival = true;
            _movementSyncPending = false;

            if (_beeAgent != null)
                _beeAgent.SetIdle();

            _assignedBeeWorkbench.StartWork(this, effectiveWorkTicks);

            SetBeeColor(workingAtBenchColor);

            Debug.Log($"[Ape] Un'ape ha iniziato a lavorare alla workbench per {effectiveWorkTicks} tick.");
        }

        private int CalculateEffectiveWorkbenchDuration(int defaultWorkTicks)
        {
            var normalizedWorkSpeed = Mathf.InverseLerp(2f, 10f, _workSpeed);
            var durationMultiplier = Mathf.Lerp(3f, 0.3f, normalizedWorkSpeed);
            var effectiveTicks = Mathf.RoundToInt(defaultWorkTicks * durationMultiplier);
            return Mathf.Clamp(effectiveTicks, 3, 30);
        }

        private bool HasQueuedOrActiveFertilizationAction()
        {
            if (_assignedLarva != null || _isGoingToLarvaToFertilize || _isFertilizingLarva)
                return true;

            if (_currentAction != null && _currentAction.GetActionType() == ActionType.Fertilizing)
                return true;

            for (var i = 0; i < _pendingActions.Count; i++)
                if (_pendingActions[i].GetActionType() == ActionType.Fertilizing)
                    return true;

            return false;
        }

        private bool HasQueuedOrActiveSleepAction()
        {
            if (_isSleeping)
                return true;

            if (_currentAction != null && _currentAction.GetActionType() == ActionType.Sleeping)
                return true;

            for (var i = 0; i < _pendingActions.Count; i++)
                if (_pendingActions[i].GetActionType() == ActionType.Sleeping)
                    return true;

            return false;
        }

        private void TryQueueSleepAction()
        {
            if (_isSleeping || _isWorkingAtBench || HasQueuedOrActiveSleepAction())
                return;

            _pendingActions.Add(new BeeAction(ActionType.Sleeping, Vector3.zero, _sleepDurationTicks));
        }

        private bool HasQueuedOrActiveWorkbenchAction()
        {
            if (_assignedBeeWorkbench != null)
                return true;

            if (_currentAction != null && _currentAction.GetActionType() == ActionType.WorkingAtBench)
                return true;

            for (var i = 0; i < _pendingActions.Count; i++)
                if (_pendingActions[i].GetActionType() == ActionType.WorkingAtBench)
                    return true;

            return false;
        }

        // Con sweetness minima la probabilita per tick resta bassa, mentre con api piu dolci
        // sale abbastanza da far partire la fertilizzazione con maggiore frequenza.
        private float GetLarvaFertilizationTriggerChance()
        {
            var normalizedSweetness = Mathf.InverseLerp(2f, 7f, _sweetness);
            return Mathf.Lerp(0.0025f, 0.025f, normalizedSweetness);
        }

        private void CompleteCurrentAction()
        {
            if (_currentAction == null)
                return;

            if (_currentAction.GetActionType() == ActionType.WorkingAtBench)
            {
                Debug.Log("[Ape] Un'azione di lavoro e terminata.");

                SetBeeColor(Color.white);

                ReleaseAssignedWorkbenchReservation();
                _isWorkingAtBench = false;
                _hasLoggedWorkbenchArrival = false;
            }
        }

        private void ReleaseAssignedWorkbenchReservation()
        {
            if (_assignedBeeWorkbench == null)
                return;

            if (!IsWorkbenchQueued(_assignedBeeWorkbench))
                _assignedBeeWorkbench.ReleaseSlot(this);

            _assignedBeeWorkbench = null;
            _hasLoggedWorkbenchArrival = false;
        }

        private bool IsWorkbenchQueued(Workbench workbench)
        {
            for (var i = 0; i < _pendingActions.Count; i++)
                if (_pendingActions[i].Workbench == workbench)
                    return true;

            return false;
        }

        private void ReleaseAllWorkbenchReservations()
        {
            if (_assignedBeeWorkbench != null)
                _assignedBeeWorkbench.ReleaseSlot(this);

            for (var i = 0; i < _pendingActions.Count; i++)
                if (_pendingActions[i].Workbench != null)
                    _pendingActions[i].Workbench.ReleaseSlot(this);

            _assignedBeeWorkbench = null;
            _hasLoggedWorkbenchArrival = false;
        }

        private void UpdateLarvaTravelTimeout()
        {
            if (_assignedLarva == null)
            {
                CancelLarvaFertilizationFlow();
                return;
            }

            var distance = GetDistance2D(transform.position, _assignedLarva.transform.position);
            if (distance < _closestLarvaDistance - LarvaProgressEpsilon)
            {
                _closestLarvaDistance = distance;
                _ticksWithoutLarvaProgress = 0;
                return;
            }

            _ticksWithoutLarvaProgress++;
            if (_ticksWithoutLarvaProgress < MaxTicksWithoutLarvaProgress)
                return;

            Debug.Log("[Ape] Larva irraggiungibile: annullo la fertilizzazione.");
            CancelLarvaFertilizationFlow();
        }

        private static float GetDistance2D(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.y), new Vector2(b.x, b.y));
        }

        private void EnsureFallbackWanderingAction()
        {
            if (_currentAction != null || _pendingActions.Count > 0)
                return;

            _currentAction = new BeeAction(ActionType.Wandering, Vector3.zero, LegacyTickMultiplier);
            _actionProgress = 0;
        }

        private void SyncMovementWithCurrentAction()
        {
            if (_beeAgent == null || _currentAction == null)
                return;

            if (_isWorkingAtBench)
            {
                _beeAgent.SetIdle();
                _movementSyncPending = false;
                return;
            }

            if (!_beeAgent.IsReady)
            {
                _movementSyncPending = true;
                return;
            }

            var actionType = _currentAction.GetActionType();
            var hasDestination = _currentAction.HasDestination();
            var destination = _currentAction.GetDestination();
            var shouldWander = actionType == ActionType.Wandering;
            var shouldMoveToTarget = !shouldWander && hasDestination;
            var shouldStayIdle = !shouldWander && !hasDestination;

            var agentAlreadyAligned =
                (shouldWander && _beeAgent.CurrentState == BeeState.BeeState.Wander) ||
                (shouldMoveToTarget && _beeAgent.CurrentState == BeeState.BeeState.MovingToTarget) ||
                (shouldStayIdle && _beeAgent.CurrentState == BeeState.BeeState.Idle) ||
                (shouldMoveToTarget && _beeAgent.CurrentState == BeeState.BeeState.Idle &&
                 GetDistance2D(transform.position, destination) <= ArrivalTolerance);

            if (_hasAppliedMovementAction &&
                _lastAppliedMovementActionType == actionType &&
                _lastAppliedMovementHadDestination == hasDestination &&
                agentAlreadyAligned &&
                (!hasDestination || Vector3.Distance(_lastAppliedMovementDestination, destination) <=
                    ActionDestinationTolerance))
            {
                _movementSyncPending = false;
                return;
            }

            if (shouldWander)
                _beeAgent.StartWandering();
            else if (shouldMoveToTarget)
                _beeAgent.SetDestination(destination);
            else
                _beeAgent.SetIdle();

            _hasAppliedMovementAction = true;
            _lastAppliedMovementActionType = actionType;
            _lastAppliedMovementHadDestination = hasDestination;
            _lastAppliedMovementDestination = destination;
            _movementSyncPending = false;
        }

        private bool CanProgressCurrentAction()
        {
            if (_currentAction == null)
                return false;

            if (!_currentAction.HasDestination())
                return true;

            return GetDistance2D(transform.position, _currentAction.GetDestination()) <= ArrivalTolerance;
        }

        private string GetSleepStatusText()
        {
            if (_isSleeping)
                return $"Sto dormendo ancora per {_sleepTicksRemaining} tick";

            var ticksUntilSleep = Mathf.Max(0,
                _awakeDurationTicks -
                (TimeManager.Instance != null ? TimeManager.Instance.TotalTicks - _lastWakeTick : 0));
            return $"Mi addormentero tra {ticksUntilSleep} tick";
        }

        private void SetBeeColor(Color color)
        {
            if (headSpriteRenderer != null)
                headSpriteRenderer.color = color;

            if (bodySpriteRenderer != null)
                bodySpriteRenderer.color = color;

            if (stingerSpriteRenderer != null)
                stingerSpriteRenderer.color = color;
        }

        private void SetBeeSortingOrder(int baseOrder)
        {
            // Bottom
            if (stingerSpriteRenderer != null)
                stingerSpriteRenderer.sortingOrder = baseOrder;

            // Middle
            if (bodySpriteRenderer != null)
                bodySpriteRenderer.sortingOrder = baseOrder + 1;

            // Top
            if (headSpriteRenderer != null)
                headSpriteRenderer.sortingOrder = baseOrder + 2;
        }
        
        private void RefreshSelectedBeeInfoPanel()
        {
            if (!_selected || BeeInfoPanelManager.Instance == null)
                return;

            BeeInfoPanelManager.Instance.ShowBeeInfo(this);
            BeeInfoPanelManager.Instance.UpdateActionVisuals(
                _currentAction,
                _pendingActions,
                _currentAction != null ? _currentAction.GetDuration() : 0,
                _actionProgress
            );
        }
        
        private void ApplyBody(BeeSpeciesDefinitionScrObj bodyDef)
        {
            Debug.Log($"[Bee] ApplyBody  species={bodyDef?.species}  clip={bodyDef?.bodyAnimationClip?.name}  animatorAssigned={bodyAnimator != null}");
            if (bodyDef == null) return;

            // Animated species: drive the Body renderer with its clip.
            if (bodyDef.bodyAnimationClip != null && bodyAnimator != null)
            {
                bodyAnimator.enabled = true;
                ApplyBodyOverrideClip(bodyDef.bodyAnimationClip);
                return;
            }

            // No clip for this species: fall back to the static body sprite.
            if (bodyAnimator != null) bodyAnimator.enabled = false;
            if (bodySpriteRenderer != null && bodyDef.bodySprite != null)
                bodySpriteRenderer.sprite = bodyDef.bodySprite;
        }

        private void ApplyBodyOverrideClip(AnimationClip clip)
        {
            if (bodyAnimator == null || clip == null) return;

            var current = bodyAnimator.runtimeAnimatorController;
            if (current == null) return;

            if (_bodyOverride == null)
            {
                var asOverride = current as AnimatorOverrideController;
                var baseController = asOverride != null ? asOverride.runtimeAnimatorController : current;
                _bodyOverride = new AnimatorOverrideController(baseController);
            }

            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            _bodyOverride.GetOverrides(overrides);
            if (overrides.Count == 0) return;

            // Remap EVERY clip to this species' clip, so it doesn't matter which clip
            // the playing state references or how many states the controller has.
            for (int i = 0; i < overrides.Count; i++)
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[i].Key, clip);

            _bodyOverride.ApplyOverrides(overrides);
            bodyAnimator.runtimeAnimatorController = _bodyOverride;
        }
    }
}