using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace Network
{
    public class NetworkSessionMonitor : MonoBehaviour
    {
        // HOST only - fires when a player fully joins the NGO session
        [HideInInspector] public UnityEvent<ulong> onPlayerConnected;

        // HOST only - fires when a player drops from the NGO session
        [HideInInspector] public UnityEvent<ulong> onPlayerDisconnected;

        // Fires if the session is lost: the host dropped, or our own connection failed (host included)
        [HideInInspector] public UnityEvent onHostLost;
        public static NetworkSessionMonitor Instance { get; private set; }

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
            NetworkManager.Singleton.OnTransportFailure += OnTransportFailure;
        }

        private void OnDestroy()
        {
            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            NetworkManager.Singleton.OnTransportFailure -= OnTransportFailure;
        }

        // Our own connection to Relay failed. Netcode stops, but reports no disconnect
        private async void OnTransportFailure()
        {
            // A session that failed to start is already handled by whoever started it
            if (!NetworkManager.Singleton.IsListening) return;

            // Clean up only once Netcode has stopped, or the clock would carry over to the next session
            while (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) await Task.Yield();

            _ = GameLobby.Instance.LeaveLobby();
            onHostLost?.Invoke();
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
            // Leaving on purpose also ends up here, but with the shutdown already in progress
            else if (!NetworkManager.Singleton.ShutdownInProgress)
            {
                Debug.Log("[NetworkSessionMonitor] Host connection lost.");
                _ = GameLobby.Instance.LeaveLobby();
                onHostLost?.Invoke();
            }
        }
    }
}