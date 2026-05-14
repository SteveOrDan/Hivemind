using System.Collections.Generic;
using Bee.BeeMovement;
using Bee.BeeState;
using Bee.Species;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// Tiene traccia di tutte le api attualmente vive e centralizza il loro spawning.
// In questo modo lo stesso manager gestisce sia l'ondata iniziale sia le nuove api nate dalle larve.
namespace Bee
{
    public class BeeManager : MonoBehaviour
    {
        private static readonly BeeSpecies[] DebugInitialSpecies =
        {
            BeeSpecies.BumbleBee,
            BeeSpecies.CarpenterBee,
            BeeSpecies.CuckooBee,
            BeeSpecies.Leafcutter
        };

        [Header("Prefab & Scene Refs")]
        [Tooltip("The bee prefab to instantiate. Use Bee PlaceHolder1.prefab.")]
        [SerializeField]
        private GameObject beePrefab;

        [Tooltip("Prefab della regina da istanziare all'inizio della partita.")] [SerializeField]
        private GameObject queenBeePrefab;

        [Tooltip("Auto-found at runtime if left empty.")] [SerializeField]
        private HiveNavMesh hiveNavMesh;

        [Tooltip("Required by Bee.cs to apply species stat modifiers. Drag in BeeSpeciesRegistry.asset.")]
        [SerializeField]
        private BeeSpeciesRegistryScrObj speciesRegistry;

        [Header("Initial Spawn")] [Tooltip("Number of bees to spawn once the NavMesh is ready.")] [SerializeField]
        private int initialBeeCount = 3;

        [Header("Hotkey Spawn")]
        [Tooltip("Key that spawns one bee at the mouse cursor (or random if cursor is off-NavMesh).")]
        [SerializeField]
        private Key spawnHotkey = Key.B;

        [Tooltip("How far (world units) the cursor can be from the NavMesh and still snap.")] [SerializeField]
        private float cursorSnapDistance = 1.5f;

        [Header("Default Bee Species")]
        [Tooltip("Species used for the head segment of newly-spawned bees.")]
        [SerializeField]
        private BeeSpecies defaultHeadSpecies = BeeSpecies.HoneyBee;

        [Tooltip("Species used for the body segment of newly-spawned bees.")] [SerializeField]
        private BeeSpecies defaultBodySpecies = BeeSpecies.HoneyBee;

        [Tooltip("Species used for the stinger segment of newly-spawned bees.")] [SerializeField]
        private BeeSpecies defaultStingerSpecies = BeeSpecies.HoneyBee;

        [Header("Debug")]
        [Tooltip("Se attivo, le 4 api iniziali spawnano come monotipo non-HoneyBee tutte diverse tra loro.")]
        [SerializeField]
        private bool debugSpawnFourNonHoneyBees;

        [SerializeField] private bool verbose;

        private readonly List<Bee> _livingBees = new();
        private bool _initialWaveSpawned;

        public static BeeManager Instance { get; private set; }

        public IReadOnlyList<Bee> LivingBees
        {
            get
            {
                CleanupDeadBees();
                return _livingBees;
            }
        }

        private void Awake()
        {
            Instance = this;
            RegisterExistingBeesInScene();
        }

        private void Start()
        {
            if (beePrefab == null)
            {
                Debug.LogError("[BeeManager] beePrefab is not assigned. Drag Bee PlaceHolder1.prefab into the field.");
                return;
            }

            if (hiveNavMesh == null)
                hiveNavMesh = FindAnyObjectByType<HiveNavMesh>();

            if (hiveNavMesh == null)
            {
                Debug.LogError(
                    "[BeeManager] No HiveNavMesh found in scene. Add a HiveNavMesh GameObject before spawning bees.");
                return;
            }

            if (hiveNavMesh.HasBakedAtLeastOnce)
                SpawnInitialWave();
            else
                hiveNavMesh.onBakeComplete.AddListener(HandleFirstBake);
        }

        private void Update()
        {
            if (!_initialWaveSpawned)
                return;

            if (Keyboard.current == null)
                return;

            if (Keyboard.current[spawnHotkey].wasPressedThisFrame)
                SpawnAtCursor();
        }

        private void OnDestroy()
        {
            if (hiveNavMesh != null)
                hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);
        }

        public void RegisterBee(Bee bee)
        {
            if (bee == null || _livingBees.Contains(bee))
                return;

            _livingBees.Add(bee);
        }

        public void UnregisterBee(Bee bee)
        {
            if (bee == null)
                return;

            _livingBees.Remove(bee);
        }

        public float GetDailyFoodConsumptionRate()
        {
            CleanupDeadBees();

            var totalDailyConsumption = 0f;
            for (var i = 0; i < _livingBees.Count; i++)
                totalDailyConsumption += _livingBees[i].GetDailyFoodConsumption();

            return totalDailyConsumption;
        }

        private void RegisterExistingBeesInScene()
        {
            _livingBees.Clear();

            var sceneBees = FindObjectsByType<Bee>(FindObjectsSortMode.None);
            for (var i = 0; i < sceneBees.Length; i++)
                RegisterBee(sceneBees[i]);
        }

        private void CleanupDeadBees()
        {
            _livingBees.RemoveAll(bee => bee == null);
        }

        private void HandleFirstBake()
        {
            if (_initialWaveSpawned)
                return;

            hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);
            SpawnInitialWave();
        }

        private void SpawnInitialWave()
        {
            if (debugSpawnFourNonHoneyBees)
                SpawnDebugInitialWave();
            else
                for (var i = 0; i < initialBeeCount; i++)
                    SpawnAtRandom();

            SpawnQueenAtRandom();

            _initialWaveSpawned = true;
            var spawnedInitialBees = debugSpawnFourNonHoneyBees ? DebugInitialSpecies.Length : initialBeeCount;
            Log($"Spawned initial wave of {spawnedInitialBees} bees and one queen.");
        }

        private void SpawnDebugInitialWave()
        {
            for (var i = 0; i < DebugInitialSpecies.Length; i++)
            {
                var debugSpecies = DebugInitialSpecies[i];
                var pos = hiveNavMesh.SampleRandomPosition();
                if (pos == Vector3.zero)
                {
                    Debug.LogWarning(
                        "[BeeManager] SampleRandomPosition returned zero while spawning debug initial bees. Hive may be empty or NavMesh not yet baked.");
                    continue;
                }

                SpawnBeeAt(pos, debugSpecies, debugSpecies, debugSpecies);
            }
        }

        public GameObject SpawnAtRandom()
        {
            var pos = hiveNavMesh.SampleRandomPosition();
            if (pos == Vector3.zero)
            {
                Debug.LogWarning(
                    "[BeeManager] SampleRandomPosition returned zero. Hive may be empty or NavMesh not yet baked.");
                return null;
            }

            return SpawnAt(pos);
        }

        public GameObject SpawnAtCursor()
        {
            if (Camera.main == null || Mouse.current == null)
                return SpawnAtRandom();

            var worldPoint = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            worldPoint.z = 0f;

            if (hiveNavMesh.TrySnapToNavMesh(worldPoint, cursorSnapDistance, out var snapped))
                return SpawnAt(snapped);

            Log("Cursor was off-NavMesh, falling back to random spawn.");
            return SpawnAtRandom();
        }

        public GameObject SpawnBeeAt(Vector3 worldPos, BeeSpecies headSpecies, BeeSpecies bodySpecies,
            BeeSpecies stingerSpecies)
        {
            var beeObject = Instantiate(beePrefab, worldPos, Quaternion.identity);
            beeObject.name = $"Bee_{_livingBees.Count + 1}";

            EnsureNavComponents(beeObject);
            SnapSpawnedAgentToNavMesh(beeObject, worldPos);
            InitializeBeeStatsIfPresent(beeObject, headSpecies, bodySpecies, stingerSpecies);

            var bee = beeObject.GetComponent<Bee>();
            RegisterBee(bee);

            Log(
                $"Spawned '{beeObject.name}' at {worldPos} with species {headSpecies}, {bodySpecies}, {stingerSpecies}. Total bees: {_livingBees.Count}.");
            return beeObject;
        }

        public GameObject SpawnAt(Vector3 worldPos)
        {
            return SpawnBeeAt(worldPos, defaultHeadSpecies, defaultBodySpecies, defaultStingerSpecies);
        }

        public GameObject SpawnQueenAtRandom()
        {
            if (queenBeePrefab == null)
            {
                Debug.LogWarning("[BeeManager] queenBeePrefab is not assigned. Queen will not spawn.");
                return null;
            }

            var pos = hiveNavMesh.SampleRandomPosition();
            if (pos == Vector3.zero)
            {
                Debug.LogWarning("[BeeManager] Could not find a valid NavMesh point for the queen.");
                return null;
            }

            var queen = Instantiate(queenBeePrefab, pos, Quaternion.identity);
            queen.name = "QueenBee";

            EnsureQueenNavComponents(queen);
            SnapSpawnedAgentToNavMesh(queen, pos);
            Log($"Spawned '{queen.name}' at {pos}.");
            return queen;
        }

        private void EnsureNavComponents(GameObject beeObject)
        {
            if (beeObject.GetComponent<NavMeshAgent>() == null)
            {
                var agent = beeObject.AddComponent<NavMeshAgent>();
                agent.updateRotation = false;
                agent.updateUpAxis = false;
                agent.baseOffset = 0f;
                agent.radius = 0.1f;
                agent.height = 0.2f;
                Log($"Added NavMeshAgent to '{beeObject.name}' at runtime.");
            }

            if (beeObject.GetComponent<BeeMovement.BeeMovement>() == null)
                beeObject.AddComponent<BeeMovement.BeeMovement>();
            if (beeObject.GetComponent<BeeAgent>() == null)
                beeObject.AddComponent<BeeAgent>();
        }

        private void EnsureQueenNavComponents(GameObject queen)
        {
            if (queen.GetComponent<NavMeshAgent>() == null)
            {
                var agent = queen.AddComponent<NavMeshAgent>();
                agent.updateRotation = false;
                agent.updateUpAxis = false;
                agent.baseOffset = 0f;
                agent.radius = 0.1f;
                agent.height = 0.2f;
                Log($"Added NavMeshAgent to '{queen.name}' at runtime.");
            }

            if (queen.GetComponent<BeeMovement.BeeMovement>() == null)
                queen.AddComponent<BeeMovement.BeeMovement>();
            if (queen.GetComponent<QueenBeeAgent>() == null)
                queen.AddComponent<QueenBeeAgent>();
            if (queen.GetComponent<QueenBeeClickHandler>() == null)
                queen.AddComponent<QueenBeeClickHandler>();
        }

        private void SnapSpawnedAgentToNavMesh(GameObject spawnedObject, Vector3 desiredWorldPosition)
        {
            if (!NavMesh.SamplePosition(desiredWorldPosition, out var hit, cursorSnapDistance, NavMesh.AllAreas))
            {
                Log($"Could not snap '{spawnedObject.name}' to NavMesh. Keeping original spawn position.");
                return;
            }

            var agent = spawnedObject.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                var wasEnabled = agent.enabled;
                agent.enabled = false;
                spawnedObject.transform.position = hit.position;
                agent.enabled = wasEnabled;

                if (agent.enabled)
                    agent.Warp(hit.position);
            }
            else
            {
                spawnedObject.transform.position = hit.position;
            }
        }

        private void InitializeBeeStatsIfPresent(GameObject beeObject, BeeSpecies headSpecies, BeeSpecies bodySpecies,
            BeeSpecies stingerSpecies)
        {
            var bee = beeObject.GetComponent<Bee>();
            if (bee == null)
                return;

            if (speciesRegistry == null)
                Debug.LogWarning(
                    "[BeeManager] speciesRegistry is not assigned. Bee.Initialize will log an error when applying species modifiers.");

            bee.Initialize(headSpecies, bodySpecies, stingerSpecies);
        }

        private void Log(string msg)
        {
            if (verbose)
            {
                // Debug.Log($"[BeeManager] {msg}");
            }
        }
    }
}