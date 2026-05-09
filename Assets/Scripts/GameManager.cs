using System.Threading.Tasks;
using Network;
using SaveAndLoad;
using UI.Loading;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    // ─── SANDBOX SUPPORT ───────────────────────────────────────────────
    // When true, GameManager skips the additive load of the game scene
    // (because we're already in a self-contained sandbox/test scene).
    // Set this to true from a bootstrapper that runs BEFORE GameManager.Awake()
    // (use [DefaultExecutionOrder(-200)] on the bootstrapper).
    public static bool IsSandboxMode { get; set; }
    // ───────────────────────────────────────────────────────────────────

    [HideInInspector] public GameData currentGameData;

    [SerializeField] private string gameSceneName = "TestGame";

    [Header("UI Roots")]
    [SerializeField] private GameObject mainMenuRoot;
    [HideInInspector] public GameObject gameRoot;

    // Fires on both HOST and CLIENT when the session is fully ready
    [HideInInspector] public UnityEvent onSessionStarted;

    // Fires on both HOST and CLIENT when the session ends
    [HideInInspector] public UnityEvent onSessionEnded;

    // Fires when JoinFriendSession is blocked because the player has guests
    [HideInInspector] public UnityEvent onJoinBlockedByGuests;
    
    // Fires when JoinFriendSession fails (wrong code, lobby full, network error...)
    [HideInInspector] public UnityEvent onJoinFailed;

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
        if (!IsSandboxMode)
        {
            SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Additive);
        }
    }

    private void Start()
    {
        GameLobby.Instance.onJoinAccepted.AddListener(OnJoinAccepted);
        HiveSessionManager.Instance.onClientReadyToPlay.AddListener(OnClientReadyToPlay);
        NetworkSessionMonitor.Instance.onHostLost.AddListener(OnHostLost);
    }

    private void OnDestroy()
    {
        GameLobby.Instance.onJoinAccepted.RemoveListener(OnJoinAccepted);
        HiveSessionManager.Instance.onClientReadyToPlay.RemoveListener(OnClientReadyToPlay);
        NetworkSessionMonitor.Instance.onHostLost.RemoveListener(OnHostLost);
    }

    // HOST - called when the player selects a hive and enters the game

    public async Task StartHostSession(GameData gameData) // Used in: Start game as host
    {
        currentGameData = gameData;

        string lobbyName = string.IsNullOrWhiteSpace(gameData.name) ? "Unnamed Hive" : gameData.name;
        await GameLobby.Instance.CreateLobby(lobbyName);

        SwitchToGame();
        onSessionStarted?.Invoke();

        Debug.Log("[GameManager] Host session started.");
    }

    // HOST trying to join a friend's session

    public async Task JoinFriendSession(string roomCode) // Used in: Join friend as client
    {
        if (GameLobby.Instance.HasGuests)
        {
            Debug.LogWarning("[GameManager] Cannot join while having guests.");
            onJoinBlockedByGuests?.Invoke();
            return;
        }
        
        await GameLobby.Instance.ShutdownSession();

        // Wait one frame for NGO to fully shut down before starting a new session
        await Task.Yield();

        bool joined = await GameLobby.Instance.RequestToJoin(roomCode);

        if (joined)
        {
            Debug.Log("[GameManager] Join request sent, waiting for host response...");
        }
        else
        {
            Debug.Log("[GameManager] Join request failed. Reconnecting...");
            
            await RestartHostSilently();
        }
    }

    private async Task RestartHostSilently()
    {
        string lobbyName = string.IsNullOrWhiteSpace(currentGameData.name) ? "Unnamed Hive" : currentGameData.name;
        await GameLobby.Instance.CreateLobby(lobbyName);

        SwitchToGame();

        Debug.Log("[GameManager] Host session restarted.");
    }

    // CLIENT - fires when GameLobby reads Accepted and StartClient() completes
    // HiveSessionManager.OnJoinAccepted handles sending the hive to the host

    private void OnJoinAccepted()
    {
        Debug.Log("[GameManager] Accepted by host, hive sync in progress...");
        
        var syncTask = new EventTask(HiveSessionManager.Instance.onClientReadyToPlay);
        var mergingTask = new LoadableTask(HiveLoader.Instance);
        
        LoadingScreen.Instance.BeginLoadingProcess(new System.Collections.Generic.List<ILoadingTask> { syncTask, mergingTask });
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
        await GameLobby.Instance.ShutdownSession();

        SwitchToMainMenu();
        onSessionEnded?.Invoke();

        Debug.Log("[GameManager] Session ended.");
    }

    // CLIENT - fires if the host connection is lost mid-session

    private void OnHostLost()
    {
        SwitchToMainMenu();
        onSessionEnded?.Invoke();

        Debug.Log("[GameManager] Host lost, returned to main menu.");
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
    }
}