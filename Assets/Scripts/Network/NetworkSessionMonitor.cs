using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace Network
{
    public class NetworkSessionMonitor : MonoBehaviour
    {
        public static NetworkSessionMonitor Instance { get; private set; }

        // HOST only - fires when a player fully joins the NGO session
        [HideInInspector] public UnityEvent<ulong> onPlayerConnected;

        // HOST only - fires when a player drops from the NGO session
        [HideInInspector] public UnityEvent<ulong> onPlayerDisconnected;

        // CLIENT only - fires if the connection to the host is lost mid-session
        [HideInInspector] public UnityEvent onHostLost;

        // Set to true before calling NetworkManager.Shutdown() to suppress
        // disconnect callbacks that would otherwise try to kick players from
        // a lobby that is already being torn down
        public bool IsShuttingDown { get; set; }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (!NetworkManager.Singleton.IsHost) return;
            Debug.Log($"[NetworkSessionMonitor] Player connected: {clientId}");
            onPlayerConnected?.Invoke(clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (IsShuttingDown) return;

            if (NetworkManager.Singleton.IsHost)
            {
                Debug.Log($"[NetworkSessionMonitor] Player disconnected: {clientId}");
                onPlayerDisconnected?.Invoke(clientId);
                _ = GameLobby.Instance.KickPlayer(clientId);
            }
            else if (clientId == NetworkManager.ServerClientId)
            {
                Debug.Log("[NetworkSessionMonitor] Host connection lost.");
                _ = GameLobby.Instance.LeaveLobby();
                onHostLost?.Invoke();
            }
        }
    }
}