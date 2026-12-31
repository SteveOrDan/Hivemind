using System.Collections.Generic;
using Bee.BeeMovement;
using Bee.BeeState;
using Bee.Species;
using Input;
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
        // Random bee names
        List<string> beeNames = new()
        {
            // --- Totally Normal Names ---
            "Barnaby",
            "Beatrice",
            "Edgar",
            "Penelope",
            "Arthur",
            "Fiona",
            "Jasper",
            "Clara",
            "Gideon",
            "Mabel",

            // --- Bee Puns & Wordplay ---
            "Bee-yoncé",
            "Justin Bie-bee",
            "Obi-Wan Ke-bee-no-bi",
            "Bee-thoven",
            "Zom-bee",
            "Wanna-bee",
            "Free-bee",
            "Plan Bee",
            "Ba-bee",
            "Wall-Bee",

            // --- Pop Culture & References ---
            "Buzz Lightyear",
            "Barry B. Benson",
            "Muhammad Ali",   
            "Nicolas Cage",   
            "Sir Buzz-a-Lot",
            "bumblebee",
            "Candyman", 
            "Wu-Tang",  

            // --- Anatomy & Bee Lore ---
            "Striper",
            "Stinger",
            "Nectar",
            "Pollen",
            "Wax-on",
            "Apis",
            "Anaphylaxis",
            "Honeycomb",
            "Queen B",
            "Major Buzzkill"
        };
        
        private static readonly BeeSpecies[] DebugInitialSpecies =
        {
            BeeSpecies.BumbleBee,
            BeeSpecies.CarpenterBee,
            BeeSpecies.CuckooBee,
            BeeSpecies.DiggerBee
        };
        
        // The 5 species that actually have art/definitions available (out of the 10
// enum entries). Debug/hotkey-spawned bees roll each part from this set.
        private static readonly BeeSpecies[] AvailableSpecies =
        {
            BeeSpecies.HoneyBee,
            BeeSpecies.BumbleBee,
            BeeSpecies.CarpenterBee,
            BeeSpecies.CuckooBee,
            BeeSpecies.DiggerBee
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
        private bool _snapshotCaptureSuspended;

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
            {
                NetworkManager.Singleton.OnClientStarted += HandleLocalClientStarted;
                // E a OnClientStopped: se la connessione finisce SENZA che
                // SubmitHive sia mai arrivato a consumare lo snapshot
                // (codice sbagliato, host che rifiuta, errore di rete), ri-
                // spawniamo localmente le ape dallo snapshot cosi l'utente
                // non perde le ape per niente.
                NetworkManager.Singleton.OnClientStopped += HandleLocalClientStopped;
            }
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

            if (Keyboard.current[spawnHotkey].wasPressedThisFrame && InputManager.Instance.Game.enabled)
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
            if (_snapshotCaptureSuspended)
                return;

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                                                  && !NetworkManager.Singleton.IsServer)
                return;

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
                    isQueen = false,
                    hasStats = true,
                    stats = bee.GetStatsData(),
                    tickLife = bee.TickLife,
                    beeName = bee.beeName,
                    isFavourite = bee.IsFavourite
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
                NetworkManager.Singleton.OnClientStopped -= HandleLocalClientStopped;
            }
        }

        // Called when the local NetworkManager has started up. Two cases:
        //
        //   IsServer == true  (StartHost was called):
        //     We've just become a host. If LateUpdate previously captured a
        //     snapshot of our bees — for example because the user clicked
        //     join, GameLobby tore down the prior host session (destroying
        //     the spawned bees), the lobby lookup then failed, and
        //     GameManager.RestartHostSilently called StartHost again — restore
        //     them now as proper Spawn()-ed network bees in this new session.
        //
        //   IsServer == false (StartClient was called):
        //     LateUpdate has been continuously maintaining
        //     _pendingSubmitSnapshots, so by this point we already have a
        //     snapshot of every local bee/queen. All we do is destroy the
        //     local orphans so they don't trip Netcode's scene sync.
        private void HandleLocalClientStarted()
        {
            if (NetworkManager.Singleton == null) return;

            var hasPendingSnapshot =
                _pendingSubmitSnapshots != null && _pendingSubmitSnapshots.Count > 0;

            if (NetworkManager.Singleton.IsServer)
            {
                if (!hasPendingSnapshot)
                {
                    // First-time host start, or no captured state. Normal
                    // BeeManager flow (TryStartInitialSpawn) will spawn the
                    // initial wave instead.
                    return;
                }

                Debug.Log(
                    $"[BeeManager.HandleLocalClientStarted] Host started with {_pendingSubmitSnapshots.Count} captured bee/queen snapshot(s) — restoring as networked entities in the new host session.");

                // Mark initial wave as already spawned so TryStartInitialSpawn
                // doesn't ALSO add a fresh wave on top of our restored bees.
                _initialWaveSpawned = true;

                foreach (var snap in _pendingSubmitSnapshots)
                {
                    if (snap == null) continue;
                    if (snap.isQueen)
                        SpawnQueenAtPosition(snap.worldPosition);
                    else
                        SpawnBeeFromSnapshot(snap, snap.worldPosition, Bee.UnassignedOwnerPlayerId);
                }

                // LateUpdate will refresh the snapshot from the newly-spawned
                // bees on the next frame, so the snapshot tracks current state.
                return;
            }

            // Client path: belt-and-braces fallback capture (in case the
            // LateUpdate mirror was somehow never populated), then destroy
            // local orphans before scene sync runs.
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

        // Called when the local client disconnects (intentional Shutdown,
        // failed connection attempt, host kick, or host rejecting the game-
        // level join). If SubmitHive has NOT yet consumed our snapshot, the
        // user's pre-join bees are still saved in _pendingSubmitSnapshots —
        // we re-spawn them locally so the user gets them back instead of
        // losing them to a wrong code or a rejected request.
        //
        // ConsumePendingBeeSnapshots empties the snapshot when SubmitHive
        // runs successfully, so a successful join + later disconnect is a
        // no-op here (intended — the host has the bees as network objects
        // in that session, and that session is over).
        private void HandleLocalClientStopped(bool wasHost)
        {
            // We only restore for the "was a client" case. If we were a host
            // and just stopped, our bees were already Spawn()-ed and the
            // shutdown destroyed them; LateUpdate captured them before the
            // destruction, so _pendingSubmitSnapshots has them ready for the
            // next host (or for a join attempt). Either way, no immediate
            // restore needed.
            if (wasHost) return;

            if (_pendingSubmitSnapshots == null || _pendingSubmitSnapshots.Count == 0)
            {
                Debug.Log(
                    "[BeeManager.HandleLocalClientStopped] Client disconnected. No pending snapshot to restore (either join succeeded or there were no pre-join bees).");
                return;
            }

            Debug.Log(
                $"[BeeManager.HandleLocalClientStopped] Client disconnected without successful SubmitHive — restoring {_pendingSubmitSnapshots.Count} pre-join bee(s)/queen(s) locally.");

            // Re-spawn each captured bee/queen at its original local-world
            // position. No translation needed — these positions were captured
            // in the user's own local hive space, and the user is returning
            // to exactly that space. SpawnBeeAt / SpawnQueenAtPosition fall
            // back to non-networked instantiation when IsListening is false,
            // which is the case here right after Shutdown.
            foreach (var snap in _pendingSubmitSnapshots)
            {
                if (snap == null) continue;
                if (snap.isQueen)
                    SpawnQueenAtPosition(snap.worldPosition);
                else
                    SpawnBeeFromSnapshot(snap, snap.worldPosition, Bee.UnassignedOwnerPlayerId);
            }

            // LateUpdate will pick up these newly-spawned bees on its next
            // pass and refresh _pendingSubmitSnapshots from the live state,
            // so the snapshot stays accurate for any future join attempts.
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
        public void SpawnBeesFromSnapshot(List<BeeSnapshotData> snapshots, Vector2Int axialOffset,
            ulong ownerPlayerId = Bee.UnassignedOwnerPlayerId)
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
                    if (SpawnQueenAtPosition(translatedPos, ownerPlayerId) != null)
                        spawnedQueens++;
                }
                else
                {
                    var spawned = SpawnBeeFromSnapshot(snap, translatedPos, ownerPlayerId);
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
        public void ResetForNewSession()
        {
            foreach (var bee in new List<Bee>(_livingBees))
                if (bee != null)
                    RemoveEntity(bee.gameObject);

            _livingBees.Clear();

            foreach (var queen in FindObjectsByType<QueenBee>(FindObjectsSortMode.None))
                if (queen != null)
                    RemoveEntity(queen.gameObject);

            _pendingSubmitSnapshots = new List<BeeSnapshotData>();
            _snapshotEverPopulated = false;
            _lastLoggedSnapshotCount = -1;
            _snapshotCaptureSuspended = true;
            _initialWaveSpawned = false;

            if (hiveNavMesh != null)
            {
                hiveNavMesh.onBakeComplete.RemoveListener(HandleFirstBake);
                hiveNavMesh.onBakeComplete.AddListener(HandleFirstBake);
            }
        }

        public void RemoveBeesOwnedBy(ulong ownerPlayerId)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
                return;

            foreach (var bee in new List<Bee>(_livingBees))
            {
                if (bee == null || bee.OwnerPlayerId != ownerPlayerId) continue;

                _livingBees.Remove(bee);
                RemoveEntity(bee.gameObject);
            }

            foreach (var queen in FindObjectsByType<QueenBee>(FindObjectsSortMode.None))
                if (queen != null && queen.OwnerPlayerId == ownerPlayerId)
                    RemoveEntity(queen.gameObject);
        }

        private static void RemoveEntity(GameObject entity)
        {
            var netObj = entity.GetComponent<NetworkObject>();
            if (netObj != null && netObj.IsSpawned)
            {
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                    netObj.Despawn(true);

                return;
            }

            Destroy(entity);
        }

        private GameObject SpawnBeeFromSnapshot(BeeSnapshotData snap, Vector3 worldPos, ulong ownerPlayerId)
        {
            var beeObject = SpawnBeeAt(
                worldPos,
                (BeeSpecies)snap.headSpecies,
                (BeeSpecies)snap.bodySpecies,
                (BeeSpecies)snap.stingerSpecies,
                ownerPlayerId);

            if (beeObject == null || !snap.hasStats)
                return beeObject;

            var bee = beeObject.GetComponent<Bee>();
            if (bee != null)
                bee.ApplySavedState(snap.stats, snap.tickLife, snap.beeName, snap.isFavourite);

            return beeObject;
        }

        private static ulong ResolveOwnerPlayerId(ulong ownerPlayerId)
        {
            if (ownerPlayerId != Bee.UnassignedOwnerPlayerId)
                return ownerPlayerId;

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                return NetworkManager.Singleton.LocalClientId;

            return Bee.UnassignedOwnerPlayerId;
        }

        private static void AssignQueenOwner(GameObject queen, ulong ownerPlayerId)
        {
            var queenBee = queen.GetComponent<QueenBee>();
            if (queenBee != null)
                queenBee.SetOwnerPlayerId(ResolveOwnerPlayerId(ownerPlayerId));
        }

        public GameObject SpawnQueenAtPosition(Vector3 worldPos, ulong ownerPlayerId = Bee.UnassignedOwnerPlayerId)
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

            AssignQueenOwner(queen, ownerPlayerId);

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
            _snapshotCaptureSuspended = false;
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
            BeeSpecies stingerSpecies, ulong ownerPlayerId = Bee.UnassignedOwnerPlayerId)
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
            bee.SetBeeName(beeNames[Random.Range(0, beeNames.Count)]);
            bee.SetOwnerPlayerId(ResolveOwnerPlayerId(ownerPlayerId));
            RegisterBee(bee);

            Log(
                $"Spawned '{beeObject.name}' at {worldPos} with species {headSpecies}, {bodySpecies}, {stingerSpecies}. Total bees: {_livingBees.Count}.");
            return beeObject;
        }

        public GameObject SpawnAt(Vector3 worldPos)
        {
            // Debug/hotkey spawns get a random mix of head/body/stinger, each part
            // rolled independently from the available species.
            return SpawnBeeAt(worldPos,
                RandomAvailableSpecies(),
                RandomAvailableSpecies(),
                RandomAvailableSpecies());
        }

        private static BeeSpecies RandomAvailableSpecies()
        {
            return AvailableSpecies[UnityEngine.Random.Range(0, AvailableSpecies.Length)];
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

            AssignQueenOwner(queen, Bee.UnassignedOwnerPlayerId);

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