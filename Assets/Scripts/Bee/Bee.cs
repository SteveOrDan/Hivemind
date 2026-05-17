using System.Collections.Generic;
using Bee.BeeState;
using Bee.Species;
using EditSystem.NurseryEditMode;
using EditSystem.WorkbenchEditMode;
using UnityEngine;

// Gestisce stats, bisogni, ciclo di vita e azioni di una singola ape.
namespace Bee
{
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
        [SerializeField] private Color fertilizingLarvaColor = new(1f, 0.5f, 0.05f, 1f);
        [SerializeField] private Color fertilizingLarvaGlowColor = new(1f, 0.75f, 0.2f, 1f);
        [SerializeField] private Color workingAtBenchColor = new(0.3f, 0.85f, 0.35f, 1f);
        private int _actionProgress;
        private float _agression;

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
        private float _energy;
        private bool _hasAppliedMovementAction;
        private bool _hasLoggedWorkbenchArrival;
        private float _hunger;

        // True durante il breve stato di fecondazione, dopo l'arrivo sulla larva.
        private bool _isFertilizingLarva;

        // True mentre l'ape sta fisicamente andando verso la larva scelta dal ministero.
        private bool _isGoingToLarvaToFertilize;
        private bool _isSleeping;

        // True mentre l'ape sta lavorando ferma sulla workbench assegnata.
        private bool _isWorkingAtBench;

        // Cooldown che limita la fertilizzazione a una sola volta al giorno in-game.
        private int _larvaFertilizationCooldownTicks;

        // Durata residua del breve stato visivo/di gameplay in cui l'ape e viola.
        private int _larvaFertilizationTicksRemaining;
        private ActionType _lastAppliedMovementActionType;
        private Vector3 _lastAppliedMovementDestination;
        private bool _lastAppliedMovementHadDestination;
        private int _lastMealTick;
        private int _lastWakeTick;

        private float _lifeSpan;
        private float _luck;
        private float _movementPlaneZ;
        private float _movementSpeed;
        private bool _movementSyncPending;
        private readonly List<BeeAction> _pendingActions = new();
        private float _resourceGathering;
        private bool _selected;
        private float _size;
        private int _sleepDurationTicks;
        private int _sleepTicksRemaining;
        private BeeSpecies[] _species;
        private float _sweetness;
        private int _tickLife;
        private int _ticksBetweenMeals;
        private float _workSpeed;

        private void Awake()
        {
            _beeAgent = GetComponent<BeeAgent>();
            _movementPlaneZ = transform.position.z;

            if (beeSpriteRenderer == null)
                beeSpriteRenderer = GetComponent<SpriteRenderer>();

            if (beeSpriteRenderer != null)
            {
                _awakeColor = beeSpriteRenderer.color;
                _defaultSortingOrder = beeSpriteRenderer.sortingOrder;
            }
        }

        private void Update()
        {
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

            ReleaseAssignedWorkbenchReservation();
        }

        public void Initialize(BeeSpecies head, BeeSpecies body, BeeSpecies stinger)
        {
            _species = new[] { head, body, stinger };

            GenerateRandomStats();
            // Debug.Log(ToString());
            ApplySpeciesModifiers();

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
            _agression = Random.Range(3f, 7f);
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
                ApplyStatModifier(speciesDefinition.agression, "Agression", ref _agression, lockedStats);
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
                $"  Agression: {_agression:F2}\n" +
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
                ("Agression", _agression.ToString("F2")),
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

            _assignedBeeWorkbench = workbench;
            _hasLoggedWorkbenchArrival = false;
            _pendingActions.Add(new BeeAction(
                ActionType.WorkingAtBench,
                workbench.GetInteractionWorldPosition(transform.position.z),
                workbench.GetDefaultWorkTime()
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
                case "Agression": return _agression;
                case "Sweetness": return _sweetness;
                case "Luck": return _luck;
                default:
                    Debug.LogWarning("Stat non trovata: " + statName);
                    return 0f;
            }
        }

        private void HandleTickPassed(int currentTick)
        {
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

        private void Eat()
        {
            if (ResourcesManager.Instance.Consume(GameResource.Food, _amountToEat))
            {
                if (TimeManager.Instance != null)
                {
                    _lastMealTick = TimeManager.Instance.TotalTicks;
                    Debug.Log("[Ape] Un'ape ha mangiato.");
                }
                // Debug.Log("TimeManager is NULL !!!");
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

        private void UpdateSleepStateVisuals(bool sleeping)
        {
            if (_beeAgent != null)
                _beeAgent.SetSleeping(sleeping);

            if (beeSpriteRenderer != null)
                beeSpriteRenderer.color = sleeping ? sleepingColor : _awakeColor;
        }

        private void UpdateFertilizationVisuals()
        {
            if (beeSpriteRenderer == null || !_isFertilizingLarva)
                return;

            var glowT = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
            beeSpriteRenderer.color = Color.Lerp(fertilizingLarvaColor, fertilizingLarvaGlowColor, glowT);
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

            if (beeSpriteRenderer != null)
            {
                beeSpriteRenderer.color = fertilizingLarvaColor;
                var larvaSpriteRenderer = _assignedLarva != null ? _assignedLarva.GetComponent<SpriteRenderer>() : null;
                beeSpriteRenderer.sortingOrder = larvaSpriteRenderer != null
                    ? larvaSpriteRenderer.sortingOrder + 1
                    : _defaultSortingOrder + 1;
            }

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

            if (beeSpriteRenderer != null)
            {
                beeSpriteRenderer.color = _awakeColor;
                beeSpriteRenderer.sortingOrder = _defaultSortingOrder;
            }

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

            if (beeSpriteRenderer != null)
            {
                beeSpriteRenderer.color = _awakeColor;
                beeSpriteRenderer.sortingOrder = _defaultSortingOrder;
            }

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
            return Vector2.Distance(currentPosition2D, larvaPosition2D) <= ActionDestinationTolerance;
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
                        _currentAction = new BeeAction(ActionType.Fertilizing, GetAssignedLarvaWorldPosition(),
                            TicksPerGameHour);
                    }
                    else if (_currentAction.GetActionType() == ActionType.WorkingAtBench && _assignedBeeWorkbench != null)
                    {
                        Debug.Log("[Ape] Un'azione di lavoro e diventata l'azione corrente.");
                        _currentAction = new BeeAction(
                            ActionType.WorkingAtBench,
                            _assignedBeeWorkbench.GetInteractionWorldPosition(transform.position.z),
                            _assignedBeeWorkbench.GetDefaultWorkTime()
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
                effectiveWorkTicks
            );

            _actionProgress = 0;
            _isWorkingAtBench = true;
            _hasLoggedWorkbenchArrival = true;
            _movementSyncPending = false;

            if (_beeAgent != null)
                _beeAgent.SetIdle();

            _assignedBeeWorkbench.StartWork(this, effectiveWorkTicks);

            if (beeSpriteRenderer != null)
                beeSpriteRenderer.color = workingAtBenchColor;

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

                if (beeSpriteRenderer != null)
                    beeSpriteRenderer.color = _awakeColor;

                ReleaseAssignedWorkbenchReservation();
                _isWorkingAtBench = false;
                _hasLoggedWorkbenchArrival = false;
            }
        }

        private void ReleaseAssignedWorkbenchReservation()
        {
            if (_assignedBeeWorkbench == null)
                return;

            _assignedBeeWorkbench.ReleaseSlot(this);
            _assignedBeeWorkbench = null;
            _hasLoggedWorkbenchArrival = false;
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
                (shouldStayIdle && _beeAgent.CurrentState == BeeState.BeeState.Idle);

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

            return Vector3.Distance(transform.position, _currentAction.GetDestination()) <= ActionDestinationTolerance;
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
    }
}