using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Input;
using SaveAndLoad;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Testing
{
    /// <summary>
    /// Bootstraps a fully-working game session inside a self-contained sandbox scene
    /// without going through the main menu / lobby / relay flow.
    ///
    /// What it does, in order:
    ///   1. Awake (execution order -200) — flips GameManager.IsSandboxMode so the GM
    ///      doesn't try to additively load the game scene on top of itself.
    ///   2. Start — waits N frames for every singleton's Awake/Start to settle, then:
    ///      a) Reconfigures UnityTransport for offline UDP loopback (sandbox only —
    ///         the changes live in memory for this play session, your inspector
    ///         values are NOT modified on disk).
    ///      b) Starts NetworkManager as a local host so NetworkBehaviour RPCs work.
    ///      c) Builds a HiveData from the inspector cell list, drops it into
    ///         GameManager.currentGameData, and calls HiveLoader.Load() directly.
    ///      d) Activates the game UI root (whatever GameCanvas/parent normally
    ///         gets toggled by GameManager.SwitchToGame in the menu flow).
    ///      e) Switches InputManager to the requested context.
    ///
    /// REQUIREMENTS — the sandbox scene must already contain pre-configured GameObjects for:
    ///   • NetworkManager (NGO + UnityTransport)
    ///   • GameManager
    ///   • GameLobby
    ///   • HiveSessionManager (with NetworkObject component)
    ///   • NetworkSessionMonitor
    ///   • HiveLoader (with cellTile, gridParent, playerHivePrefab, tilemapPrefab wired)
    ///   • InputManager
    ///   • GameUIController + the UI roots it expects
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class SandboxBootstrapper : MonoBehaviour
    {
        [Header("Sandbox Hive")]
        [Tooltip("Display name of the test hive.")]
        [SerializeField] private string sandboxHiveName = "Sandbox Hive";

        [Tooltip("Cells (axial offset coordinates) that make up the test room. " +
                 "Leave empty to use a small default cluster around the origin.")]
        [SerializeField] private List<Vector2Int> testRoomCells = new List<Vector2Int>();

        [Header("Networking")]
        [Tooltip("Start NetworkManager as a local host so NetworkBehaviour RPCs work. " +
                 "Leave on unless you have a reason to disable it (e.g. testing the " +
                 "no-network code path).")]
        [SerializeField] private bool startLocalHost = true;

        [Tooltip("Local IP for the offline-host transport. 127.0.0.1 is fine for " +
                 "single-editor sandboxing. Use a LAN IP if you want a second machine " +
                 "to connect.")]
        [SerializeField] private string localHostAddress = "127.0.0.1";

        [Tooltip("Local port for the offline-host transport.")]
        [SerializeField] private ushort localHostPort = 7777;

        [Header("UI")]
        [Tooltip("The parent GameObject of all in-game UI (typically 'GameCanvas'). " +
                 "Normally activated by GameManager.SwitchToGame() in the menu flow. " +
                 "Drop GameCanvas (or whatever holds gameUI/editModeUI/chatUI/networkUI) here.")]
        [SerializeField] private GameObject gameUIRoot;

        [Header("Behaviour")]
        [Tooltip("Frames to wait after Awake before starting the host and loading the hive. " +
                 "1 is enough on most setups; bump to 2 if a singleton's Start() races the load.")]
        [SerializeField] private int framesToWaitBeforeLoad = 1;

        [Tooltip("Initial input context to switch to once the hive is loaded.")]
        [SerializeField] private InputContext initialInputContext = InputContext.Game;

        [Tooltip("If true, logs every step of the boot sequence.")]
        [SerializeField] private bool verbose = true;

        private void Awake()
        {
            // Must be set BEFORE GameManager.Awake() runs, hence the -200 execution order.
            GameManager.IsSandboxMode = true;
            Log("Sandbox mode enabled. GameManager will skip its additive scene load.");
        }

        private IEnumerator Start()
        {
            // Let every singleton finish its own Awake() and Start() before we touch them.
            for (int i = 0; i < Mathf.Max(1, framesToWaitBeforeLoad); i++)
                yield return null;

            if (!ValidateSingletons()) yield break;

            // 1) Start NGO as a local host so NetworkBehaviour RPCs (CellEditModeManager,
            //    HiveSessionManager, etc.) work.
            if (startLocalHost)
            {
                if (NetworkManager.Singleton == null)
                {
                    Debug.LogError("[SandboxBootstrapper] NetworkManager.Singleton is null. " +
                                   "Add a NetworkManager GameObject to the sandbox scene.");
                    yield break;
                }

                if (!NetworkManager.Singleton.IsListening)
                {
                    ConfigureTransportForOfflineHost();

                    NetworkManager.Singleton.StartHost();
                    Log("NetworkManager started as local host.");

                    // Give NGO one frame to spawn NetworkObjects (HiveSessionManager etc.)
                    // before we start firing things that might call RPCs.
                    yield return null;
                }
                else
                {
                    Log("NetworkManager already listening, skipping StartHost.");
                }
            }

            // 2) Build a default test hive if the inspector list is empty.
            if (testRoomCells == null || testRoomCells.Count == 0)
                testRoomCells = DefaultTestCluster();

            HiveData testHiveData = BuildTestHive(testRoomCells);

            // 3) Inject into GameManager so the rest of the project sees a "current game".
            GameManager.Instance.currentGameData = GameData.Create(
                id: "sandbox-001",
                name: sandboxHiveName,
                hiveData: testHiveData
            );
            Log($"Injected GameData '{sandboxHiveName}' with {testRoomCells.Count} cells.");

            // 4) Drive the loader directly — bypasses GameLobby, relay, the session-start
            //    event chain, and any RPCs that would normally fan out the hive data.
            HiveLoader.Instance.Load(new NetworkHiveData
            {
                playerId = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening
                    ? NetworkManager.Singleton.LocalClientId
                    : 0UL,
                hiveData = testHiveData,
                axialOffset = Vector2Int.zero
            });
            Log("HiveLoader.Load() invoked with test hive.");

            // 5) Activate the game UI root. In the menu flow this is what
            //    GameManager.SwitchToGame() does via gameRoot.SetActive(true).
            if (gameUIRoot != null)
            {
                gameUIRoot.SetActive(true);
                Log($"Game UI root '{gameUIRoot.name}' activated.");
            }
            else
            {
                Debug.LogWarning("[SandboxBootstrapper] gameUIRoot is not assigned. " +
                                 "If your in-game UI is not visible, drag the parent " +
                                 "GameObject of gameUI/editModeUI/chatUI/networkUI " +
                                 "(usually 'GameCanvas') into the gameUIRoot field.");
            }

            // 6) Switch input context so player controls actually respond.
            if (InputManager.Instance != null)
            {
                InputManager.Instance.SwitchContext(initialInputContext);
                Log($"InputManager switched to '{initialInputContext}'.");
            }
            else
            {
                Debug.LogWarning("[SandboxBootstrapper] InputManager.Instance is null - " +
                                 "input context not switched. Check that an InputManager " +
                                 "GameObject exists in the sandbox scene.");
            }

            Log("Sandbox boot complete.");
        }

        // --- Helpers ----------------------------------------------------------

        /// <summary>
        /// Reconfigures UnityTransport for offline UDP loopback. The production
        /// menu flow uses WebSockets + Unity Relay (see GameLobby.CreateLobby), but
        /// in the sandbox there's no relay allocation, so we switch the in-memory
        /// transport state to plain UDP pointing at localhost.
        /// 
        /// IMPORTANT: This modifies the UnityTransport component instance at runtime
        /// only. The serialized values on the scene/prefab asset are NOT changed,
        /// so the menu flow's WebSocket+Relay setup is preserved when you exit play
        /// mode or run from MainMenu.
        /// </summary>
        private void ConfigureTransportForOfflineHost()
        {
            UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();

            if (transport == null)
            {
                Debug.LogWarning("[SandboxBootstrapper] No UnityTransport on NetworkManager - " +
                                 "skipping offline transport setup. If StartHost fails, your " +
                                 "transport may need manual configuration.");
                return;
            }

            // SetConnectionData() also resets the internal protocol to "UnityTransport"
            // (i.e. non-relay), which is what we want.
            transport.SetConnectionData(localHostAddress, localHostPort, listenAddress: "0.0.0.0");

            // WebSockets require relay data; we don't have any, so disable them for
            // this play session. (UseWebSockets is a public field on UnityTransport.)
            if (transport.UseWebSockets)
            {
                transport.UseWebSockets = false;
                Log("UnityTransport: WebSockets disabled for sandbox session.");
            }

            Log($"UnityTransport configured for offline host at {localHostAddress}:{localHostPort}.");
        }

        private bool ValidateSingletons()
        {
            bool ok = true;

            if (GameManager.Instance == null)
            {
                Debug.LogError("[SandboxBootstrapper] GameManager.Instance is null. " +
                               "Add a GameManager GameObject to the sandbox scene.");
                ok = false;
            }
            if (HiveLoader.Instance == null)
            {
                Debug.LogError("[SandboxBootstrapper] HiveLoader.Instance is null. " +
                               "Add a HiveLoader GameObject (with cellTile, gridParent, " +
                               "playerHivePrefab, tilemapPrefab wired) to the sandbox scene.");
                ok = false;
            }
            return ok;
        }

        private static HiveData BuildTestHive(List<Vector2Int> cells)
        {
            // HiveData.AddRoom takes a HashSet<Vector3Int>.
            HashSet<Vector3Int> cellSet = new HashSet<Vector3Int>(
                cells.Select(c => new Vector3Int(c.x, c.y, 0))
            );

            HiveData hive = new HiveData();
            hive.AddRoom(cellSet);
            return hive;
        }

        /// <summary>
        /// Small default hex cluster around the origin so the sandbox is never empty.
        /// Note: hex grid offset conventions vary — if this doesn't render as a clean
        /// flower in your project, just edit Test Room Cells in the inspector.
        /// </summary>
        private static List<Vector2Int> DefaultTestCluster()
        {
            return new List<Vector2Int>
            {
                new Vector2Int( 0,  0),
                new Vector2Int( 1,  0),
                new Vector2Int(-1,  0),
                new Vector2Int( 0,  1),
                new Vector2Int( 0, -1),
                new Vector2Int( 1, -1),
                new Vector2Int(-1,  1),
            };
        }

        private void Log(string msg)
        {
            if (verbose) Debug.Log($"[SandboxBootstrapper] {msg}");
        }
    }
    
}