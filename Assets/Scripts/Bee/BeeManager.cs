using System.Collections.Generic;
using Bee.BeeMovement;
using Bee.BeeState;
using Bee.Species;
using Unity.Netcode;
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

        // Snapshot delle ape locali catturate prima che la scene sync di
        // Netcode le distrugga. Aggiornato CONTINUAMENTE in LateUpdate finche
        // siamo in single-player (o pre-join). Una volta che le ape locali
        // spariscono, smettiamo di aggiornare e teniamo l'ultimo stato noto
        // cosi ConsumePendingBeeSnapshots() ha sempre dati validi da inviare
        // all'host, indipendentemente da quando esattamente sparisce.
        private List<BeeSnapshotData> _pendingSubmitSnapshots = new();
        private bool _snapshotEverPopulated;
        private int _lastLoggedSnapshotCount = -1;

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

            // Aspettiamo DUE segnali prima di fare lo spawn iniziale:
            //   1) la NavMesh ha fatto almeno un bake
            //   2) siamo l'host (o non c'e networking — single-player)
            //
            // Prima la facevamo solo sul bake: questo significa che il client
            // poteva spawnare ape locali in modo orphan PRIMA che la sua
            // connessione al server fosse stabilita, lasciando NetworkObject
            // mai Spawn()-ati nella scena -> al collegamento Netcode si
            // arrabbia per GlobalObjectIdHash duplicati durante la scene sync.
            if (hiveNavMesh.HasBakedAtLeastOnce)
                TryStartInitialSpawn();
            else
                hiveNavMesh.onBakeComplete.AddListener(HandleFirstBake);

            // Se la network non e ancora partita come server al momento dello
            // Start, ci abboniamo a OnServerStarted cosi TryStartInitialSpawn
            // viene rieseguito appena diventiamo host.
            if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer)
                NetworkManager.Singleton.OnServerStarted += HandleServerStarted;

            // E ci abboniamo anche a OnClientStarted: se per qualsiasi motivo
            // (test in editor, race condition, bug) abbiamo api locali non
            // Spawn()-ate al momento in cui il client parte, le ripuliamo qui
            // PRIMA che la scene sync di Netcode le veda e si arrabbi.
            if (NetworkManager.Singleton != null)
                NetworkManager.Singleton.OnClientStarted += HandleLocalClientStarted;
        }

        private void Update()
        {
            if (!_initialWaveSpawned)
                return;

            // Solo l'host puo spawnare via hotkey: spawning su un client puro
            // creerebbe una bee locale che non e syncata.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return;

            if (Keyboard.current == null)
                return;

            if (Keyboard.current[spawnHotkey].wasPressedThisFrame)
                SpawnAtCursor();
        }

        // Aggiorna continuamente lo snapshot delle ape locali in modo che,
        // qualunque sia il timing del momento in cui Netcode le distrugge,
        // abbiamo sempre lo stato piu' recente pronto da inviare all'host
        // nella SubmitHive.
        //
        // Catturiamo TUTTE le ape locali, sia quelle gia' Spawn()-ate (caso
        // dell'utente che era host e ora sta passando a client di un'altra
        // sessione: i suoi bee sono network objects sul SUO server prima dello
        // shutdown) sia gli orfani (caso single-player puro, ape mai Spawn()-ate).
        //
        // Regola chiave: se la scansione corrente restituisce > 0 entries,
        // sovrascriviamo lo snapshot. Se restituisce 0, lasciamo lo snapshot
        // precedente intatto — questa e' la fase critica subito dopo il
        // NetworkManager.Shutdown, quando le ape sono appena state distrutte
        // e non vogliamo perdere lo stato che avevamo un attimo fa.
        //
        // Questo LateUpdate gira PRIMA della PostLateUpdate dove Netcode
        // esegue ProcessServerShutdown, quindi nello stesso frame dello
        // shutdown la cattura avviene prima della distruzione delle ape.
        private void LateUpdate()
        {
            var fresh = BuildLocalSnapshot();
            if (fresh.Count == 0)
                return; // niente da aggiornare; teniamo l'ultimo snapshot non-vuoto

            if (fresh.Count != _lastLoggedSnapshotCount)
            {
                Debug.Log($"[BeeManager.LateUpdate] Snapshot updated: {fresh.Count} bee/queen(s).");
                _lastLoggedSnapshotCount = fresh.Count;
            }

            _pendingSubmitSnapshots = fresh;
            _snapshotEverPopulated = true;
        }

        // Costruisce uno snapshot di tutte le ape locali presenti nella scena
        // — sia worker che regine — senza filtrare per stato di Spawn. Usato
        // sia da LateUpdate (capture continuo) sia da HandleLocalClientStarted
        // (fallback se LateUpdate non ha ancora avuto la possibilita di girare).
        private List<BeeSnapshotData> BuildLocalSnapshot()
        {
            var result = new List<BeeSnapshotData>();

            foreach (var bee in _livingBees)
            {
                if (bee == null) continue;

                var genes = bee.GetSpeciesGenes();
                result.Add(new BeeSnapshotData
                {
                    worldPosition = bee.transform.position,
                    headSpecies = (int)(genes != null && genes.Length > 0 ? genes[0] : defaultHeadSpecies),
                    bodySpecies = (int)(genes != null && genes.Length > 1 ? genes[1] : defaultBodySpecies),
                    stingerSpecies = (int)(genes != null && genes.Length > 2 ? genes[2] : defaultStingerSpecies),
                    isQueen = false
                });
            }

            var allQueens = FindObjectsByType<QueenBee>(FindObjectsSortMode.None);
            foreach (var queen in allQueens)
            {
                if (queen == null) continue;
                result.Add(new BeeSnapshotData
                {
                    worldPosition = queen.transform.position,
                    isQueen = true
                });
            }

            return result;
        }

        private void OnDestroy()
        {
            if (hiveNavMesh != null)
                hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);

            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
                NetworkManager.Singleton.OnClientStarted -= HandleLocalClientStarted;
            }
        }

        // Called when the local NetworkManager has started up as a client (NOT
        // a host). LateUpdate has been continuously maintaining
        // _pendingSubmitSnapshots, so by this point we already have a snapshot
        // of every local bee/queen. All this method does is destroy the local
        // orphans so they don't trip Netcode's scene sync.
        private void HandleLocalClientStarted()
        {
            // StartHost calls both OnServerStarted AND OnClientStarted. If we
            // became a host, our bees were spawned via Spawn(true) — leave them.
            if (NetworkManager.Singleton == null) return;
            if (NetworkManager.Singleton.IsServer) return;

            // Belt-and-braces: if for some reason the LateUpdate mirror was
            // never populated (BeeManager started after the user already
            // joined?), capture one final time NOW from whatever is left.
            if (!_snapshotEverPopulated)
            {
                var fallback = BuildLocalSnapshot();
                if (fallback.Count > 0)
                {
                    _pendingSubmitSnapshots = fallback;
                    _snapshotEverPopulated = true;
                }
            }

            Debug.Log(
                $"[BeeManager.HandleLocalClientStarted] Client started. Holding {_pendingSubmitSnapshots.Count} captured bee/queen snapshot(s) for transfer. Destroying local orphans now.");

            // Destroy the local orphans. We have their state in _pendingSubmitSnapshots.
            var snapshot = new List<Bee>(_livingBees);
            foreach (var bee in snapshot)
            {
                if (bee == null) continue;
                var netObj = bee.GetComponent<NetworkObject>();
                if (netObj == null || !netObj.IsSpawned)
                {
                    _livingBees.Remove(bee);
                    Destroy(bee.gameObject);
                }
            }

            var allQueens = FindObjectsByType<QueenBee>(FindObjectsSortMode.None);
            foreach (var queen in allQueens)
            {
                if (queen == null) continue;
                var netObj = queen.GetComponent<NetworkObject>();
                if (netObj == null || !netObj.IsSpawned)
                    Destroy(queen.gameObject);
            }
        }

        // Drains and returns the captured snapshot. HiveSessionManager.SubmitHive
        // calls this once when it's ready to ship the data to the host.
        public List<BeeSnapshotData> ConsumePendingBeeSnapshots()
        {
            Debug.Log(
                $"[BeeManager.ConsumePendingBeeSnapshots] Returning {_pendingSubmitSnapshots.Count} snapshot(s) to caller. (_snapshotEverPopulated={_snapshotEverPopulated})");
            var result = _pendingSubmitSnapshots;
            _pendingSubmitSnapshots = new List<BeeSnapshotData>();
            _snapshotEverPopulated = false;
            return result;
        }

        // Server-only: spawns every bee in the snapshot in the merged world at
        // the world position the client recorded, translated by the world delta
        // corresponding to that client's axial offset in the merged hive grid.
        // Each spawn goes through SpawnBeeAt / SpawnQueenAtPosition, which call
        // NetworkObject.Spawn(true) so all peers (including the original
        // sender) see them.
        public void SpawnBeesFromSnapshot(List<BeeSnapshotData> snapshots, Vector2Int axialOffset)
        {
            Debug.Log(
                $"[BeeManager.SpawnBeesFromSnapshot] Called with {(snapshots == null ? 0 : snapshots.Count)} snapshot(s), axialOffset={axialOffset}.");
            if (snapshots == null || snapshots.Count == 0) return;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
            {
                Debug.LogWarning("[BeeManager] SpawnBeesFromSnapshot can only run on the server.");
                return;
            }

            var worldDelta = HiveLoader.Instance != null
                ? HiveLoader.Instance.WorldDeltaForCellAxialOffset(axialOffset)
                : Vector3.zero;

            Debug.Log($"[BeeManager.SpawnBeesFromSnapshot] worldDelta for offset {axialOffset} = {worldDelta}");

            var spawnedBees = 0;
            var spawnedQueens = 0;

            foreach (var snap in snapshots)
            {
                if (snap == null) continue;
                var translatedPos = snap.worldPosition + worldDelta;
                Debug.Log(
                    $"[BeeManager.SpawnBeesFromSnapshot] Spawning {(snap.isQueen ? "queen" : "bee")} at original={snap.worldPosition} translated={translatedPos}");

                if (snap.isQueen)
                {
                    if (SpawnQueenAtPosition(translatedPos) != null)
                        spawnedQueens++;
                }
                else
                {
                    var spawned = SpawnBeeAt(
                        translatedPos,
                        (BeeSpecies)snap.headSpecies,
                        (BeeSpecies)snap.bodySpecies,
                        (BeeSpecies)snap.stingerSpecies);
                    if (spawned != null)
                        spawnedBees++;
                }
            }

            Debug.Log(
                $"[BeeManager.SpawnBeesFromSnapshot] DONE: {spawnedBees} bee(s) + {spawnedQueens} queen(s) spawned at offset {axialOffset}.");
        }

        // Server-only spawn of a queen at a specific position (vs. the random-
        // navmesh-point version used for the initial wave). Used by
        // SpawnBeesFromSnapshot; same Spawn(true) network handshake.
        public GameObject SpawnQueenAtPosition(Vector3 worldPos)
        {
            if (queenBeePrefab == null)
            {
                Debug.LogWarning("[BeeManager] queenBeePrefab is not assigned.");
                return null;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return null;

            var queen = Instantiate(queenBeePrefab, worldPos, Quaternion.identity);
            queen.name = "QueenBee";

            EnsureQueenNavComponents(queen);
            SnapSpawnedAgentToNavMesh(queen, worldPos);

            var netObj = queen.GetComponent<NetworkObject>();
            if (netObj != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer
                && !netObj.IsSpawned)
                netObj.Spawn(true);

            return queen;
        }

        // Triggered when the NavMesh finishes its first bake. We don't spawn
        // here directly — we ask TryStartInitialSpawn to check whether the
        // network condition is also met yet.
        private void HandleFirstBake()
        {
            if (hiveNavMesh != null)
                hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);
            TryStartInitialSpawn();
        }

        // Triggered when the local NetworkManager starts as a server (host).
        // Same idea: ask the dispatcher, it'll spawn if navmesh is ready too.
        private void HandleServerStarted()
        {
            if (NetworkManager.Singleton != null)
                NetworkManager.Singleton.OnServerStarted -= HandleServerStarted;
            TryStartInitialSpawn();
        }

        // Single point of "should we spawn the initial wave now?". Called from
        // both HandleFirstBake and HandleServerStarted; whichever fires last
        // is the one that actually triggers the spawn.
        private void TryStartInitialSpawn()
        {
            if (_initialWaveSpawned) return;
            if (hiveNavMesh == null || !hiveNavMesh.HasBakedAtLeastOnce) return;

            // If a network connection is up AND we're a client, don't spawn —
            // the server will replicate. In every other case (no network at
            // all, or network up as host) spawn locally. The "no network"
            // path is the single-player phase before the player enters a
            // host code: bees, queen, and the rest of the simulation are
            // alive locally even though they're not network-spawned yet.
            var hasNetwork = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            if (hasNetwork && !NetworkManager.Singleton.IsServer)
                return;

            SpawnInitialWave();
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

        private void SpawnInitialWave()
        {
            // Server-only: i client ricevono le api spawnate via NetworkObject.Spawn.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
            {
                _initialWaveSpawned = true; // we still mark it so Update doesn't keep retrying
                return;
            }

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
            // In multiplayer solo il server fa spawn. Se siamo client, non
            // facciamo nulla — chi vuole spawnare deve passare per un ServerRpc.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !NetworkManager.Singleton.IsServer)
            {
                Debug.LogWarning("[BeeManager] SpawnBeeAt chiamato su un client; ignorato. Solo il server puo spawnare api.");
                return null;
            }

            var beeObject = Instantiate(beePrefab, worldPos, Quaternion.identity);
            beeObject.name = $"Bee_{_livingBees.Count + 1}";

            EnsureNavComponents(beeObject);
            SnapSpawnedAgentToNavMesh(beeObject, worldPos);

            // Network-spawn cosi i client ricevono l'oggetto e i NetworkVariable.
            // Il prefab deve avere NetworkObject + essere registrato nel
            // NetworkPrefabsList del NetworkManager — vedi README.
            var netObj = beeObject.GetComponent<NetworkObject>();
            if (netObj != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                if (!netObj.IsSpawned)
                    netObj.Spawn(true);
            }

            // SetSpeciesNetworked deve essere chiamato DOPO Spawn cosi i
            // NetworkVariable possono essere scritti dal server.
            var beeForSpecies = beeObject.GetComponent<Bee>();
            if (beeForSpecies != null)
            {
                if (netObj != null && netObj.IsSpawned)
                    beeForSpecies.SetSpeciesNetworked(headSpecies, bodySpecies, stingerSpecies);
                else
                    InitializeBeeStatsIfPresent(beeObject, headSpecies, bodySpecies, stingerSpecies);
            }
            else
            {
                InitializeBeeStatsIfPresent(beeObject, headSpecies, bodySpecies, stingerSpecies);
            }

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

            // Server-only: come per le worker bees, lo spawn della regina deve
            // partire dall'host cosi la NetworkObject viene replicata ai client.
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
            {
                Debug.LogWarning("[BeeManager] SpawnQueenAtRandom chiamato su un client; ignorato.");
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

            // Network-spawn. SENZA questa chiamata la regina rimane orphan
            // NetworkObject e fa esplodere la scene sync al join del client
            // (errore GlobalObjectIdHash duplicato).
            var netObj = queen.GetComponent<NetworkObject>();
            if (netObj != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                if (!netObj.IsSpawned)
                    netObj.Spawn(true);
            }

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