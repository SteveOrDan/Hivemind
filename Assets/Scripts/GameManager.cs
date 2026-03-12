using System.Threading.Tasks;
using Network;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [HideInInspector] public HiveData currentHive;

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

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Additive);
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

    public async Task StartHostSession(HiveData hiveData)
    {
        currentHive = hiveData;

        string lobbyName = string.IsNullOrWhiteSpace(hiveData.name) ? "Unnamed Hive" : hiveData.name;
        await GameLobby.Instance.CreateLobby(lobbyName);

        SwitchToGame();
        onSessionStarted?.Invoke();

        Debug.Log("[GameManager] Host session started.");
    }

    // HOST trying to join a friend's session

    public async Task JoinFriendSession(string roomCode)
    {
        if (GameLobby.Instance.HasGuests)
        {
            Debug.LogWarning("[GameManager] Cannot join while having guests.");
            onJoinBlockedByGuests?.Invoke();
            return;
        }

        await GameLobby.Instance.ShutdownSession();

        ResetState();

        // Wait one frame for NGO to fully shut down before starting a new session
        await Task.Yield();

        await GameLobby.Instance.RequestToJoin(roomCode);

        Debug.Log("[GameManager] Join request sent, waiting for host response...");
    }

    // CLIENT - fires when GameLobby reads Accepted and StartClient() completes
    // HiveSessionManager.OnJoinAccepted handles sending the hive to the host

    private void OnJoinAccepted()
    {
        Debug.Log("[GameManager] Accepted by host, hive sync in progress...");
    }

    // CLIENT - fires when merged hive is built and ready to display

    private void OnClientReadyToPlay(HiveData mergedHive)
    {
        SwitchToGame();
        onSessionStarted?.Invoke();
        Debug.Log("[GameManager] Client session started.");
    }

    // Called by both HOST and CLIENT to end the session and return to menu

    public async Task EndSession()
    {
        await GameLobby.Instance.ShutdownSession();

        ResetState();
        SwitchToMainMenu();
        onSessionEnded?.Invoke();

        Debug.Log("[GameManager] Session ended.");
    }

    // CLIENT - fires if the host connection is lost mid-session

    private void OnHostLost()
    {
        ResetState();
        SwitchToMainMenu();
        onSessionEnded?.Invoke();

        Debug.Log("[GameManager] Host lost, returned to main menu.");
    }

    // UI switching

    private void SwitchToGame()
    {
        mainMenuRoot.SetActive(false);
        gameRoot.SetActive(true);
    }

    private void SwitchToMainMenu()
    {
        gameRoot.SetActive(false);
        mainMenuRoot.SetActive(true);
    }

    // Reset game world state before returning to menu or switching sessions

    private void ResetState()
    {
        currentHive = null;
    }
}