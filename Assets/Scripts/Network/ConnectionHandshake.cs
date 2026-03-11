using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace Network
{
    /// <summary>
    /// Monitors the NGO session after GameLobby completes the accept/reject handshake.
    /// The handshake itself (Pending/Accepted/Rejected) is handled entirely by
    /// GameLobby via Lobby polling before NGO ever starts.
    ///
    /// This class is responsible only for:
    ///   - Notifying when players connect or disconnect from the NGO session
    ///   - Cleaning up the lobby slot when a player drops
    /// </summary>
    public class ConnectionHandshake : MonoBehaviour
    {
        public static ConnectionHandshake Instance { get; private set; }

        // HOST only - fires when a player fully joins the NGO session
        [HideInInspector] public UnityEvent<ulong> onPlayerConnected;

        // HOST only - fires when a player drops from the NGO session
        [HideInInspector] public UnityEvent<ulong> onPlayerDisconnected;

        // CLIENT only - fires if the connection to the host is lost mid-session
        [HideInInspector] public UnityEvent onHostLost;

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
            Debug.Log($"[ConnectionHandshake] Player connected: {clientId}");
            onPlayerConnected?.Invoke(clientId);
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (NetworkManager.Singleton.IsHost)
            {
                Debug.Log($"[ConnectionHandshake] Player disconnected: {clientId}");
                onPlayerDisconnected?.Invoke(clientId);

                // Free the lobby slot so another player can take their place
                _ = GameLobby.Instance.KickPlayer(clientId.ToString());
            }
            else if (clientId == NetworkManager.ServerClientId)
            {
                Debug.Log("[ConnectionHandshake] Host connection lost.");
                _ = GameLobby.Instance.LeaveLobby();
                onHostLost?.Invoke();
            }
        }
    }
}