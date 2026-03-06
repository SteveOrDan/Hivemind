using Unity.Netcode;
using UnityEngine;

namespace Network
{
    public class LobbyTester : MonoBehaviour
    {
        [SerializeField] private GameLobby gameLobby;
        [SerializeField] private ConnectionHandshake handshake;

        private string _lobbyCodeInput = "";
        private string _statusLog = "Ready.";
        private ulong _pendingClientId;
        private string _pendingPlayerName = "";
        private bool _hasPendingRequest;

        private void Start()
        {
            // ConnectionHandshake events - handshake logic
            handshake.onJoinRequestReceived.AddListener(OnJoinRequestReceived);
            handshake.onJoinAccepted.AddListener(OnJoinAccepted);
            handshake.onJoinRejected.AddListener(OnJoinRejected);

            // NGO connection events - low level diagnostics
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
            NetworkManager.Singleton.OnTransportFailure += OnTransportFailure;
        }

        private void OnDestroy()
        {
            handshake.onJoinRequestReceived.RemoveListener(OnJoinRequestReceived);
            handshake.onJoinAccepted.RemoveListener(OnJoinAccepted);
            handshake.onJoinRejected.RemoveListener(OnJoinRejected);

            if (NetworkManager.Singleton == null) return;
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
            NetworkManager.Singleton.OnTransportFailure -= OnTransportFailure;
        }

        // ConnectionHandshake event handlers

        private void OnJoinRequestReceived(JoinRequest request)
        {
            _pendingClientId = request.ClientId;
            _pendingPlayerName = request.PlayerName;
            _hasPendingRequest = true;
            Log($"Join request from: {request.PlayerName} [{request.ClientId}]");
        }

        private void OnJoinAccepted()
        {
            Log("Accepted by host - handshake complete.");
        }

        private void OnJoinRejected()
        {
            Log("Rejected by host.");
        }

        // NGO diagnostic handlers

        private void OnClientConnected(ulong clientId)
        {
            Log($"NGO: client connected [{clientId}]");
        }

        private void OnClientDisconnected(ulong clientId)
        {
            Log($"NGO: client disconnected [{clientId}]");
        }

        private void OnTransportFailure()
        {
            Log("NGO: transport failure - relay connection lost.");
        }

        // OnGUI - no Canvas needed

        private void OnGUI()
        {
            float x = 20;
            float y = 20;
            float w = 220;
            float h = 40;
            float pad = 10;

            GUI.Box(new Rect(x - 5, y - 5, w + 10, 580), "Lobby Tester");
            y += 25;

            GUI.Label(new Rect(x, y, w, 40), _statusLog);
            y += 50;

            if (gameLobby.IsInLobby)
            {
                GUI.Label(new Rect(x, y, w, 20), $"Code: {gameLobby.LobbyCode}");
                y += 25;
            }

            // HOST

            GUI.Label(new Rect(x, y, w, 20), "--- HOST ---");
            y += 25;

            if (GUI.Button(new Rect(x, y, w, h), "1. Create Lobby"))
                _ = gameLobby.CreateLobby("Test Hive");
            y += h + pad;

            if (GUI.Button(new Rect(x, y, w, h), "2. Open Room"))
                _ = gameLobby.OpenRoom();
            y += h + pad;

            if (GUI.Button(new Rect(x, y, w, h), "3. Close Room"))
                _ = gameLobby.CloseRoom();
            y += h + pad;

            if (_hasPendingRequest)
            {
                GUI.Label(new Rect(x, y, w, 20), $"Request from: {_pendingPlayerName}");
                y += 25;

                if (GUI.Button(new Rect(x, y, (w / 2) - 5, h), "Accept"))
                {
                    handshake.AcceptClient(_pendingClientId);
                    _hasPendingRequest = false;
                }

                if (GUI.Button(new Rect(x + (w / 2) + 5, y, (w / 2) - 5, h), "Reject"))
                {
                    handshake.RejectClient(_pendingClientId);
                    _hasPendingRequest = false;
                }

                y += h + pad;
            }

            if (GUI.Button(new Rect(x, y, w, h), "Delete Lobby"))
                _ = gameLobby.DeleteLobby();
            y += h + pad;

            // CLIENT

            GUI.Label(new Rect(x, y, w, 20), "--- CLIENT ---");
            y += 25;

            _lobbyCodeInput = GUI.TextField(new Rect(x, y, w, h), _lobbyCodeInput);
            y += h + pad;

            if (GUI.Button(new Rect(x, y, w, h), "Request to Join"))
                _ = gameLobby.RequestToJoin(_lobbyCodeInput.Trim().ToUpper());
            y += h + pad;

            if (GUI.Button(new Rect(x, y, w, h), "Leave Lobby"))
                _ = gameLobby.LeaveLobby();
            y += h + pad;

            if (GUI.Button(new Rect(x, y, w, h), "Debug Lobby State"))
                gameLobby.DebugLobby();
        }

        private void Log(string message)
        {
            _statusLog = message;
            Debug.Log($"[LobbyTester] {message}");
        }
    }
}