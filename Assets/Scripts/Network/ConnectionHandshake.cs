using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace Network
{
    public class JoinRequest
    {
        public ulong ClientId;
        public string PlayerName;
    }

    public class ConnectionHandshake : MonoBehaviour
    {
        public static ConnectionHandshake Instance { get; private set; }
        
        private const string MsgRequestJoin = "RequestJoin";
        private const string MsgJoinAccepted = "JoinAccepted";
        private const string MsgJoinRejected = "JoinRejected";

        // HOST only - fires when a pending client sends a join request
        [HideInInspector] public UnityEvent<JoinRequest> onJoinRequestReceived;

        // CLIENT only - fires when the host accepts this client
        [HideInInspector] public UnityEvent onJoinAccepted;

        // CLIENT only - fires when the host rejects this client
        [HideInInspector] public UnityEvent onJoinRejected;
        
        private readonly HashSet<ulong> _acceptedClients = new();
        
        public IReadOnlyList<ulong> AcceptedClients => new List<ulong>(_acceptedClients);
        public bool IsClientAccepted(ulong clientId) => _acceptedClients.Contains(clientId);
        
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

        private void OnEnable()
        {
            SubscribeToConnectionEvents();
        }

        private void Start()
        {
            SubscribeToConnectionEvents();
        }

        private void OnDisable()
        {
            if (NetworkManager.Singleton == null) return;

            NetworkManager.Singleton.OnConnectionEvent -= OnConnectionEvent;

            if (NetworkManager.Singleton.CustomMessagingManager == null) return;
            
            NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MsgRequestJoin);
            NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MsgJoinAccepted);
            NetworkManager.Singleton.CustomMessagingManager.UnregisterNamedMessageHandler(MsgJoinRejected);
        }
        
        private void SubscribeToConnectionEvents()
        {
            if (NetworkManager.Singleton == null) return;

            // Check for exiting subscriptions to the event to avoid duplicate calls to the handler
            NetworkManager.Singleton.OnConnectionEvent -= OnConnectionEvent;
            
            NetworkManager.Singleton.OnConnectionEvent += OnConnectionEvent;
        }

        private void OnConnectionEvent(NetworkManager nManager, ConnectionEventData connectionData)
        {
            switch (connectionData.EventType)
            {
                case ConnectionEvent.ClientConnected:
                    OnClientConnected(connectionData.ClientId);
                    break;
                
                case ConnectionEvent.ClientDisconnected:
                    OnClientDisconnected(connectionData.ClientId);
                    break;
                
                case ConnectionEvent.PeerConnected:
                    break;
                
                case ConnectionEvent.PeerDisconnected:
                    break;
                
                default:
                    Debug.LogWarning("[Handshake] Unhandled connection event: " + connectionData.EventType);
                    break;
            }
        }
        
        private void OnClientConnected(ulong clientId)
        {
            if (NetworkManager.Singleton.IsHost)
            {
                _acceptedClients.Add(NetworkManager.Singleton.LocalClientId);
                RegisterHostHandlers();
                Debug.Log($"[Handshake] Client {clientId} connected, waiting for RequestJoin.");
            }
            else
            {
                RegisterClientHandlers();
                SendJoinRequest();
            }
        }

        // TODO: Check because it doesn't make any sense
        private void OnClientDisconnected(ulong clientId)
        {
            _acceptedClients.Remove(clientId);
            
            if (!NetworkManager.Singleton.IsHost &&
                clientId == NetworkManager.ServerClientId)
            {
                Debug.Log("[Handshake] Host disconnected before handshake completed.");
                NetworkManager.Singleton.Shutdown();
                onJoinRejected?.Invoke();
            }
        }

        private void RegisterHostHandlers()
        {
            NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(
                MsgRequestJoin,
                (senderId, reader) =>
                {
                    reader.ReadValueSafe(out ForceNetworkSerializeByMemcpy<FixedString64Bytes> nameWrapper);
                    string playerName = nameWrapper.Value.ToString();

                    Debug.Log($"[Handshake] Received RequestJoin from {senderId} ({playerName})");

                    onJoinRequestReceived?.Invoke(new JoinRequest
                    {
                        ClientId = senderId,
                        PlayerName = playerName
                    });
                }
            );
        }

        private void RegisterClientHandlers()
        {
            NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(
                MsgJoinAccepted,
                (_, _) =>
                {
                    Debug.Log("[Handshake] Accepted by host.");
                    onJoinAccepted?.Invoke();
                }
            );

            NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(
                MsgJoinRejected,
                (_, _) =>
                {
                    Debug.Log("[Handshake] Rejected by host.");
                    NetworkManager.Singleton.Shutdown();
                    onJoinRejected?.Invoke();
                }
            );
        }

        private void SendJoinRequest()
        {
            var writer = new FastBufferWriter(64, Allocator.Temp);
            using (writer)
            {
                var playerName = new ForceNetworkSerializeByMemcpy<FixedString64Bytes>(
                    new FixedString64Bytes(GameLobby.Instance.PlayerName)
                );
                writer.WriteValueSafe(playerName);
                
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(
                    MsgRequestJoin, 
                    NetworkManager.ServerClientId, 
                    writer
                );
            }

            Debug.Log($"[Handshake] Sent RequestJoin as '{GameLobby.Instance.PlayerName}'");
        }

        public void AcceptClient(ulong clientId)
        {
            if (!NetworkManager.Singleton.IsHost) return;
            
            _acceptedClients.Add(clientId);

            var writer = new FastBufferWriter(0, Allocator.Temp);
            using (writer)
            {
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(
                    MsgJoinAccepted, clientId, writer
                );
            }

            Debug.Log($"[Handshake] Sent JoinAccepted to {clientId}");
        }

        public void RejectClient(ulong clientId)
        {
            if (!NetworkManager.Singleton.IsHost) return;

            var writer = new FastBufferWriter(0, Allocator.Temp);
            using (writer)
            {
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(
                    MsgJoinRejected, clientId, writer
                );
            }

            // Give the message a frame to be delivered before disconnecting
            StartCoroutine(DisconnectNextFrame(clientId));

            Debug.Log($"[Handshake] Sent JoinRejected to {clientId}");
        }

        private System.Collections.IEnumerator DisconnectNextFrame(ulong clientId)
        {
            yield return null;
            NetworkManager.Singleton.DisconnectClient(clientId);
        }
    }
}