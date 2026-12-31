using System.Collections.Generic;
using System.Threading.Tasks;
using EditSystem;
using Input;
using Network;
using SaveAndLoad;
using UI.Loading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;
    // ───────────────────────────────────────────────────────────────────

    [HideInInspector] public GameData currentGameData;

    [SerializeField] private string gameSceneName = "TestGame";

    [Header("UI Roots")] [SerializeField] private GameObject mainMenuRoot;

    [HideInInspector] public GameObject gameRoot;

    // Fires on both HOST and CLIENT when the session is fully ready
    [HideInInspector] public UnityEvent onSessionStarted;

    // Fires on both HOST and CLIENT when the session ends
    [HideInInspector] public UnityEvent onSessionEnded;

    // Fires when JoinFriendSession is blocked because the player has guests
    [HideInInspector] public UnityEvent onJoinBlockedByGuests;

    // Fires when JoinFriendSession fails (wrong code, lobby full, network error...)
    [HideInInspector] public UnityEvent onJoinFailed;

    // ─── SANDBOX SUPPORT ───────────────────────────────────────────────
    // When true, GameManager skips the additive load of the game scene
    // (because we're already in a self-contained sandbox/test scene).
    // Set this to true from a bootstrapper that runs BEFORE GameManager.Awake()
    // (use [DefaultExecutionOrder(-200)] on the bootstrapper).
    public static bool IsSandboxMode { get; set; }

    // Set while a join request is running
    private ManualNetworkTask _joinTask;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // In sandbox mode the game scene is already the active scene -
        // skip the additive load that the main menu flow normally needs.
        if (!IsSandboxMode) SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Additive);
    }

    private void Start()
    {
        GameLobby.Instance.onJoinAccepted.AddListener(OnJoinAccepted);
        GameLobby.Instance.onJoinRejected.AddListener(OnJoinRejected);
        HiveSessionManager.Instance.onClientReadyToPlay.AddListener(OnClientReadyToPlay);
        NetworkSessionMonitor.Instance.onHostLost.AddListener(OnHostLost);
    }

    private void OnDestroy()
    {
        GameLobby.Instance.onJoinAccepted.RemoveListener(OnJoinAccepted);
        GameLobby.Instance.onJoinRejected.RemoveListener(OnJoinRejected);
        HiveSessionManager.Instance.onClientReadyToPlay.RemoveListener(OnClientReadyToPlay);
        NetworkSessionMonitor.Instance.onHostLost.RemoveListener(OnHostLost);
    }

    // HOST - called when the player selects a hive and enters the game

    /// Returns false, staying in the menu, if the online session could not be created.
    public async Task<bool> StartHostSession(GameData gameData) // Used in: Start game as host
    {
        currentGameData = gameData;

        var lobbyName = string.IsNullOrWhiteSpace(gameData.name) ? "Unnamed Hive" : gameData.name;
        if (!await GameLobby.Instance.CreateLobby(lobbyName)) return false;

        SwitchToGame();
        onSessionStarted?.Invoke();

        Debug.Log("[GameManager] Host session started.");
        return true;
    }

    // HOST trying to join a friend's session

    public async Task JoinFriendSession(string roomCode) // Used in: Join friend as client
    {
        if (_joinTask != null) return;

        roomCode = roomCode.Trim();
        if (roomCode.Length == 0) return;

        // If this join failed, the friend's hive would stay loaded as ours and be saved over our own
        if (NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsHost)
        {
            Debug.LogWarning("[GameManager] Cannot join another session while being a guest.");
            return;
        }

        if (GameLobby.Instance.HasGuests)
        {
            Debug.LogWarning("[GameManager] Cannot join while having guests.");
            onJoinBlockedByGuests?.Invoke();
            return;
        }

        // Our session is closed until the friend answers, so cover the game: nothing in it works
        _joinTask = new ManualNetworkTask();
        LoadingScreen.Instance.BeginLoadingProcess(new List<ILoadingTask> { _joinTask });

        await GameLobby.Instance.ShutdownSession();

        // Wait one frame for NGO to fully shut down before starting a new session
        await Task.Yield();

        var joined = await GameLobby.Instance.RequestToJoin(roomCode);

        if (joined)
        {
            // Moving the bar also restarts the loading screen's own 30 second limit
            _joinTask?.UpdateProgress(0.5f);
            LoadingScreen.Instance.SetTitle("WAITING FOR APPROVAL...");
            Debug.Log("[GameManager] Join request sent, waiting for host response...");
        }
        else
        {
            Debug.Log("[GameManager] Join request failed. Reconnecting...");

            await RestartHostSilently();
            FinishJoin();
        }
    }

    private void FinishJoin()
    {
        _joinTask?.Complete();
        _joinTask = null;
    }

    private async void OnJoinRejected()
    {
        Debug.Log("[GameManager] Join rejected. Reconnecting...");
        _joinTask?.UpdateProgress(0.9f);
        LoadingScreen.Instance.SetTitle();

        await GameLobby.Instance.ShutdownSession();
        await RestartHostSilently();
        FinishJoin();

        onJoinFailed?.Invoke();
    }

    private void CleanupSessionWorld()
    {
        if (HiveLoader.Instance != null) HiveLoader.Instance.DestroyAllHives();
        HiveRegistry.Clear();
        if (Bee.BeeManager.Instance != null) Bee.BeeManager.Instance.ResetForNewSession();
        if (TimeManager.Instance != null) TimeManager.Instance.ResetClock();
        if (ResourcesManager.Instance != null) ResourcesManager.Instance.ResetForNewSession();
    }

    private async Task RestartHostSilently()
    {
        if (currentGameData == null) return;

        var lobbyName = string.IsNullOrWhiteSpace(currentGameData.name) ? "Unnamed Hive" : currentGameData.name;

        if (!await GameLobby.Instance.CreateLobby(lobbyName))
        {
            // Without a session the game cannot be played: go back to the menu
            await EndSession();
            return;
        }

        SwitchToGame();

        Debug.Log("[GameManager] Host session restarted.");
    }

    // CLIENT - fires when GameLobby reads Accepted and StartClient() completes
    // HiveSessionManager.OnJoinAccepted handles sending the hive to the host

    private void OnJoinAccepted()
    {
        Debug.Log("[GameManager] Accepted by host, hive sync in progress...");
        FinishJoin();

        var syncTask = new EventTask(HiveSessionManager.Instance.onClientReadyToPlay);
        var mergingTask = new LoadableTask(HiveLoader.Instance);

        LoadingScreen.Instance.BeginLoadingProcess(new List<ILoadingTask> { syncTask, mergingTask });
    }

    // CLIENT - fires when merged hive is built and ready to display

    private void OnClientReadyToPlay()
    {
        SwitchToGame();
        // onSessionStarted?.Invoke();
        Debug.Log("[GameManager] Client session started.");
    }

    // Called by both HOST and CLIENT to end the session and return to menu

    public async Task EndSession()
    {
        // Resources gathered since the last build are only in memory
        if (NetworkManager.Singleton.IsHost) SaveAndLoadSystem.Service?.SaveGameData(currentGameData);

        // Not awaited: closing the lobby can take seconds, only Netcode has to stop before the cleanup
        _ = GameLobby.Instance.ShutdownSession();
        while (NetworkManager.Singleton.IsListening) await Task.Yield();

        CleanupSessionWorld();
        onSessionEnded?.Invoke(); // before the game UI is switched off, or it would miss it
        SwitchToMainMenu();

        Debug.Log("[GameManager] Session ended.");
    }

    // Fires on both HOST and CLIENT if the connection is lost mid-session

    private void OnHostLost()
    {
        // Only visible if a loading screen is open, e.g. while joining
        LoadingScreen.Instance.Cancel("The connection was lost.");
        CleanupSessionWorld();
        onSessionEnded?.Invoke();
        SwitchToMainMenu();

        Debug.Log("[GameManager] Connection lost, returned to main menu.");
    }

    // UI switching

    private void SwitchToGame()
    {
        if (mainMenuRoot != null) mainMenuRoot.SetActive(false);
        if (gameRoot != null) gameRoot.SetActive(true);
    }

    private void SwitchToMainMenu()
    {
        if (gameRoot != null) gameRoot.SetActive(false);
        if (mainMenuRoot != null) mainMenuRoot.SetActive(true);

        // Edit mode outlives the session: left open, E would do nothing in the next game
        if (EditingSystemInputHandler.Instance != null) EditingSystemInputHandler.Instance.ExitEditMode();
        InputManager.Instance.SwitchContext(InputContext.MainMenu);
    }
}