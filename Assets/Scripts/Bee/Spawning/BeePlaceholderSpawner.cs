using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Bees
{
    /// <summary>
    /// Spawns bee placeholders into the hive for testing NavMesh navigation.
    ///
    /// What it does:
    ///   - Waits for HiveNavMesh.onBakeComplete (the first bake) before spawning,
    ///     so bees never land off-NavMesh.
    ///   - Spawns <see cref="initialBeeCount"/> bees at random walkable points
    ///     once the NavMesh is ready.
    ///   - Lets you spawn additional bees at the mouse cursor by pressing
    ///     <see cref="spawnHotkey"/> (default: B).
    ///   - Ensures each spawned bee has NavMeshAgent + BeeMovement + BeeAgent
    ///     and calls Bee.Initialize with the configured default species so the
    ///     stats/lifecycle component doesn't crash on the first tick.
    ///   - BeeAgent finds HiveNavMesh on its own via FindAnyObjectByType in Start,
    ///     so no per-bee wiring is required.
    ///
    /// Scene setup:
    ///   - Drop this on any GameObject in the sandbox/test scene.
    ///   - Assign Bee PlaceHolder1.prefab to the beePrefab field.
    ///   - Assign HiveNavMesh in the scene to the hiveNavMesh field
    ///     (auto-found at runtime if left empty).
    ///   - Assign your BeeSpeciesRegistryScrObj to speciesRegistry so Bee.cs
    ///     can apply species modifiers.
    /// </summary>
    public class BeePlaceholderSpawner : MonoBehaviour
    {
        [Header("Prefab & Scene Refs")]
        [Tooltip("The bee prefab to instantiate. Use Bee PlaceHolder1.prefab.")]
        [SerializeField] private GameObject beePrefab;

        [Tooltip("Prefab della regina da istanziare all'inizio della partita.")]
        [SerializeField] private GameObject queenBeePrefab;

        [Tooltip("Auto-found at runtime if left empty.")]
        [SerializeField] private HiveNavMesh hiveNavMesh;

        [Tooltip("Required by Bee.cs to apply species stat modifiers. " +
                 "Drag in BeeSpeciesRegistry.asset.")]
        [SerializeField] private BeeSpeciesRegistryScrObj speciesRegistry;

        [Header("Initial Spawn")]
        [Tooltip("Number of bees to spawn once the NavMesh is ready.")]
        [SerializeField] private int initialBeeCount = 3;

        [Header("Hotkey Spawn")]
        [Tooltip("Key that spawns one bee at the mouse cursor (or random if cursor is off-NavMesh).")]
        [SerializeField] private Key spawnHotkey = Key.B;

        [Tooltip("How far (world units) the cursor can be from the NavMesh and still snap.")]
        [SerializeField] private float cursorSnapDistance = 1.5f;

        [Header("Default Bee Species")]
        [Tooltip("Species used for the head segment of newly-spawned bees.")]
        [SerializeField] private BeeSpecies defaultHeadSpecies = BeeSpecies.HoneyBee;
        [Tooltip("Species used for the body segment of newly-spawned bees.")]
        [SerializeField] private BeeSpecies defaultBodySpecies = BeeSpecies.HoneyBee;
        [Tooltip("Species used for the stinger segment of newly-spawned bees.")]
        [SerializeField] private BeeSpecies defaultStingerSpecies = BeeSpecies.HoneyBee;

        [Header("Debug")]
        [SerializeField] private bool verbose;

        private readonly List<GameObject> _spawnedBees = new();
        private bool _initialWaveSpawned;

        // â”€â”€â”€ Unity lifecycle â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        private void Start()
        {
            if (beePrefab == null)
            {
                Debug.LogError("[BeePlaceholderSpawner] beePrefab is not assigned. " +
                               "Drag Bee PlaceHolder1.prefab into the field.");
                return;
            }

            if (hiveNavMesh == null)
                hiveNavMesh = FindAnyObjectByType<HiveNavMesh>();

            if (hiveNavMesh == null)
            {
                Debug.LogError("[BeePlaceholderSpawner] No HiveNavMesh found in scene. " +
                               "Add a HiveNavMesh GameObject before spawning bees.");
                return;
            }

            // If the NavMesh has already baked once before we got here (e.g. if our
            // Start runs late), spawn immediately. Otherwise wait for the first bake.
            if (hiveNavMesh.HasBakedAtLeastOnce)
                SpawnInitialWave();
            else
                hiveNavMesh.onBakeComplete.AddListener(HandleFirstBake);
        }

        private void OnDestroy()
        {
            if (hiveNavMesh != null)
                hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);
        }

        private void Update()
        {
            if (!_initialWaveSpawned) return;
            if (Keyboard.current == null) return;
            if (Keyboard.current[spawnHotkey].wasPressedThisFrame)
                SpawnAtCursor();
        }

        // â”€â”€â”€ Spawning paths â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        private void HandleFirstBake()
        {
            // Only spawn the initial wave once. The bake event fires on every
            // hive change; we don't want a fresh wave each time the player edits.
            if (_initialWaveSpawned) return;

            hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);
            SpawnInitialWave();
        }

        private void SpawnInitialWave()
        {
            for (int i = 0; i < initialBeeCount; i++)
                SpawnAtRandom();

            SpawnQueenAtRandom();

            _initialWaveSpawned = true;
            Log($"Spawned initial wave of {initialBeeCount} bees and one queen.");
        }

        /// <summary>
        /// Public API: spawns one bee at a random walkable point in the hive.
        /// Returns the spawned GameObject, or null if no walkable point was found.
        /// </summary>
        public GameObject SpawnAtRandom()
        {
            Vector3 pos = hiveNavMesh.SampleRandomPosition();
            if (pos == Vector3.zero)
            {
                Debug.LogWarning("[BeePlaceholderSpawner] SampleRandomPosition returned zero. " +
                                 "Hive may be empty or NavMesh not yet baked.");
                return null;
            }
            return SpawnAt(pos);
        }

        /// <summary>
        /// Public API: spawns one bee at the mouse cursor's world position,
        /// snapped to the nearest walkable NavMesh point. Falls back to a random
        /// position if the cursor is too far from the NavMesh.
        /// </summary>
        public GameObject SpawnAtCursor()
        {
            if (Camera.main == null || Mouse.current == null)
                return SpawnAtRandom();

            Vector3 worldPoint = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            worldPoint.z = 0f;

            if (hiveNavMesh.TrySnapToNavMesh(worldPoint, cursorSnapDistance, out Vector3 snapped))
                return SpawnAt(snapped);

            Log("Cursor was off-NavMesh â€” falling back to random spawn.");
            return SpawnAtRandom();
        }

        /// <summary>
        /// Public API: spawns one bee at an exact world position. The caller is
        /// responsible for making sure the position is on the NavMesh â€” use
        /// SpawnAtRandom or SpawnAtCursor if you're not sure.
        /// </summary>
        /// <summary>
        /// Spawna un'ape in una posizione precisa inizializzandola con le tre specie passate,
        /// invece che con le specie di default del prefab/spawner.
        /// </summary>
        public GameObject SpawnBeeAt(Vector3 worldPos, BeeSpecies headSpecies, BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
        {
            GameObject bee = Instantiate(beePrefab, worldPos, Quaternion.identity);
            bee.name = $"Bee_{_spawnedBees.Count + 1}";
            EnsureNavComponents(bee);
            SnapSpawnedAgentToNavMesh(bee, worldPos);
            InitializeBeeStatsIfPresent(bee, headSpecies, bodySpecies, stingerSpecies);
            _spawnedBees.Add(bee);
            Log($"Spawned '{bee.name}' at {worldPos} with species {headSpecies}, {bodySpecies}, {stingerSpecies}. Total bees: {_spawnedBees.Count}.");
            return bee;
        }
        public GameObject SpawnAt(Vector3 worldPos)
        {
            GameObject bee = Instantiate(beePrefab, worldPos, Quaternion.identity);
            bee.name = $"Bee_{_spawnedBees.Count + 1}";

            EnsureNavComponents(bee);
            SnapSpawnedAgentToNavMesh(bee, worldPos);
            InitializeBeeStatsIfPresent(bee, defaultHeadSpecies, defaultBodySpecies, defaultStingerSpecies);

            _spawnedBees.Add(bee);
            Log($"Spawned '{bee.name}' at {worldPos}. Total bees: {_spawnedBees.Count}.");
            return bee;
        }

        /// <summary>
        /// Spawna la regina in un punto casuale valido della NavMesh.
        /// Ritorna il GameObject istanziato, oppure null se manca il prefab o non esiste un punto valido.
        /// </summary>
        public GameObject SpawnQueenAtRandom()
        {
            if (queenBeePrefab == null)
            {
                Debug.LogWarning("[BeePlaceholderSpawner] queenBeePrefab is not assigned. Queen will not spawn.");
                return null;
            }

            Vector3 pos = hiveNavMesh.SampleRandomPosition();
            if (pos == Vector3.zero)
            {
                Debug.LogWarning("[BeePlaceholderSpawner] Could not find a valid NavMesh point for the queen.");
                return null;
            }

            GameObject queen = Instantiate(queenBeePrefab, pos, Quaternion.identity);
            queen.name = "QueenBee";

            EnsureQueenNavComponents(queen);
            SnapSpawnedAgentToNavMesh(queen, pos);
            Log($"Spawned '{queen.name}' at {pos}.");
            return queen;
        }

        // â”€â”€â”€ Component wiring â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        /// <summary>
        /// Adds NavMeshAgent + BeeMovement + BeeAgent if they're missing from
        /// the prefab, so this spawner works even with the unmodified
        /// Bee PlaceHolder1.prefab. For real usage, you'll want to add these
        /// to the prefab itself (in the editor) and tune NavMeshAgent settings.
        /// </summary>
        private void EnsureNavComponents(GameObject bee)
        {
            // NavMeshAgent must exist before BeeMovement.Awake runs.
            // Order matters: BeeMovement requires NavMeshAgent, BeeAgent requires BeeMovement.
            if (bee.GetComponent<NavMeshAgent>() == null)
            {
                NavMeshAgent agent = bee.AddComponent<NavMeshAgent>();
                // Sensible 2D defaults â€” BeeMovement.Awake also sets these but
                // we set them up front so the agent never has a frame of bad config.
                agent.updateRotation = false;
                agent.updateUpAxis   = false;
                agent.baseOffset     = 0f;
                agent.radius         = 0.1f;   // bee-sized
                agent.height         = 0.2f;
                Log($"Added NavMeshAgent to '{bee.name}' at runtime. " +
                    "Consider adding it to the prefab so settings are tuned visually.");
            }

            if (bee.GetComponent<BeeMovement>() == null) bee.AddComponent<BeeMovement>();
            if (bee.GetComponent<BeeAgent>()    == null) bee.AddComponent<BeeAgent>();
        }

        /// <summary>
        /// Aggiunge i componenti di navigazione necessari alla regina.
        /// Usa QueenBeeAgent invece di BeeAgent, cosi il movimento della regina
        /// resta separato da quello delle api comuni.
        /// </summary>
        private void EnsureQueenNavComponents(GameObject queen)
        {
            if (queen.GetComponent<NavMeshAgent>() == null)
            {
                NavMeshAgent agent = queen.AddComponent<NavMeshAgent>();
                agent.updateRotation = false;
                agent.updateUpAxis   = false;
                agent.baseOffset     = 0f;
                agent.radius         = 0.1f;
                agent.height         = 0.2f;
                Log($"Added NavMeshAgent to '{queen.name}' at runtime.");
            }

            if (queen.GetComponent<BeeMovement>() == null) queen.AddComponent<BeeMovement>();
            if (queen.GetComponent<QueenBeeAgent>() == null) queen.AddComponent<QueenBeeAgent>();
            if (queen.GetComponent<QueenBeeClickHandler>() == null) queen.AddComponent<QueenBeeClickHandler>();
        }


        /// <summary>
        /// Forza il GameObject spawnato sul punto NavMesh piu vicino e, se presente,
        /// usa NavMeshAgent.Warp per inizializzare correttamente l'agente.
        /// Questo evita errori del tipo "failed to create agent because it is not close enough to the navmesh".
        /// </summary>
        private void SnapSpawnedAgentToNavMesh(GameObject spawnedObject, Vector3 desiredWorldPosition)
        {
            if (!NavMesh.SamplePosition(desiredWorldPosition, out NavMeshHit hit, cursorSnapDistance, NavMesh.AllAreas))
            {
                Log($"Could not snap '{spawnedObject.name}' to NavMesh. Keeping original spawn position.");
                return;
            }

            NavMeshAgent agent = spawnedObject.GetComponent<NavMeshAgent>();
            if (agent != null)
            {
                // Disabilita temporaneamente l'agente durante il posizionamento iniziale,
                // cosi Unity non prova a crearlo in una posizione non ancora valida.
                bool wasEnabled = agent.enabled;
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

        /// <summary>
        /// Calls Bee.Initialize with the configured default species so the
        /// stats / hunger / sleep lifecycle in Bee.cs doesn't run on uninitialised
        /// values (which would make the bee die on the first TimeManager tick).
        /// No-op if the prefab doesn't carry a Bee component.
        /// </summary>
        private void InitializeBeeStatsIfPresent(GameObject bee, BeeSpecies headSpecies, BeeSpecies bodySpecies, BeeSpecies stingerSpecies)
        {
            Bee beeStats = bee.GetComponent<Bee>();
            if (beeStats == null) return;

            if (speciesRegistry == null)
            {
                Debug.LogWarning("[BeePlaceholderSpawner] speciesRegistry is not assigned. " +
                                 "Bee.Initialize will log an error when applying species modifiers. " +
                                 "Drag BeeSpeciesRegistry.asset into the speciesRegistry field.");
            }

            beeStats.Initialize(headSpecies, bodySpecies, stingerSpecies);
        }

        // â”€â”€â”€ Logging â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

        private void Log(string msg)
        {
            if (verbose) Debug.Log($"[BeePlaceholderSpawner] {msg}");
        }
    }
}

