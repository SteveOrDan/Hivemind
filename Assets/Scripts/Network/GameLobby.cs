using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.Events;
using Random = UnityEngine.Random;

namespace Network
{
    public enum JoinStatus
    {
        Pending, 
        Accepted, 
        Rejected
    }

    public class JoinRequest
    {
        public string PlayerId;
        public string PlayerName;
    }
    
    public class GameLobby : MonoBehaviour
    {
        public static GameLobby Instance { get; private set; }

        private const int MaxPlayers = 4;
        private const string PlayerNamePrefsKey = "PlayerName";
        private const string RelayJoinCodeKey = "RelayJoinCode";
        private const string PlayerNameKey = "PlayerName";
        private const string JoinStatusKey = "JoinStatus";
        private const float HeartbeatInterval = 15f;
        private const float PollInterval = 2f;

        private Lobby _joinedLobby;
        private float _heartbeatTimer;
        private float _pollTimer;
        private bool _isPolling;
        private readonly HashSet<string> _handledRequests = new ();

        public Lobby JoinedLobby => _joinedLobby;
        public string LobbyCode => _joinedLobby?.LobbyCode;
        public bool IsInLobby => _joinedLobby != null;

        private bool IsLobbyHost =>
            _joinedLobby != null &&
            _joinedLobby.HostId == AuthenticationService.Instance.PlayerId;

        private string _playerName;
        public string PlayerName
        {
            get => _playerName;
            set
            {
                _playerName = value;
                PlayerPrefs.SetString(PlayerNamePrefsKey, _playerName);
            }
        }

        // HOST only - fires when a pending player is waiting for approval
        [HideInInspector] public UnityEvent<JoinRequest> onJoinRequestReceived;

        // CLIENT only - fires when the host accepts this player
        // By the time this fires, NGO is already starting up
        [HideInInspector] public UnityEvent onJoinAccepted;

        // CLIENT only - fires when the host rejects this player
        [HideInInspector] public UnityEvent onJoinRejected;

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _playerName = PlayerPrefs.GetString(PlayerNamePrefsKey, "Player" + Random.Range(0, 1000));
            _ = InitializeUnityAuthentication();
        }

        private void Update()
        {
            HandleHeartbeat();
            HandlePolling();
        }

        private async Task InitializeUnityAuthentication()
        {
            try
            {
                if (UnityServices.State == ServicesInitializationState.Initialized) return;

                InitializationOptions options = new InitializationOptions();
                options.SetProfile(Random.Range(0, 100000).ToString());

                await UnityServices.InitializeAsync(options);
                await AuthenticationService.Instance.SignInAnonymouslyAsync();

                Debug.Log($"[GameLobby] Signed in as {AuthenticationService.Instance.PlayerId}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] Auth failed: {e.Message}");
            }
        }
        
        public async Task CreateLobby(string lobbyName)
        {
            try
            {
                Allocation allocation = await AllocateRelay();
                if (allocation == null) return;

                string relayJoinCode = await GetRelayJoinCode(allocation);
                if (relayJoinCode == null) return;

                string finalLobbyName = string.IsNullOrWhiteSpace(lobbyName) ? "Unnamed Hive" : lobbyName;

                _joinedLobby = await LobbyService.Instance.CreateLobbyAsync(
                    finalLobbyName,
                    MaxPlayers,
                    new CreateLobbyOptions
                    {
                        IsPrivate = true,
                        Data = new Dictionary<string, DataObject>
                        {
                            [RelayJoinCodeKey] = new DataObject(
                                DataObject.VisibilityOptions.Member,
                                relayJoinCode
                            )
                        }
                    }
                );

                NetworkManager.Singleton
                    .GetComponent<UnityTransport>()
                    .SetRelayServerData(allocation.ToRelayServerData("wss"));

                NetworkManager.Singleton.StartHost();

                Debug.Log($"[GameLobby] Session started. Code: {_joinedLobby.LobbyCode}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] CreateLobby failed: {e.Message}");
            }
        }

        public async Task<string> OpenRoom()
        {
            if (!IsLobbyHost) return null;
            try
            {
                _joinedLobby = await LobbyService.Instance.UpdateLobbyAsync(
                    _joinedLobby.Id,
                    new UpdateLobbyOptions { IsPrivate = false }
                );

                _isPolling = true;
                Debug.Log($"[GameLobby] Room opened. Code: {_joinedLobby.LobbyCode}");
                return _joinedLobby.LobbyCode;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] OpenRoom failed: {e.Message}");
                return null;
            }
        }

        public async Task CloseRoom()
        {
            if (!IsLobbyHost) return;
            try
            {
                _joinedLobby = await LobbyService.Instance.UpdateLobbyAsync(
                    _joinedLobby.Id,
                    new UpdateLobbyOptions { IsPrivate = true }
                );
                Debug.Log("[GameLobby] Room closed.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] CloseRoom failed: {e.Message}");
            }
        }

        public async Task AcceptPlayer(string playerId)
        {
            if (!IsLobbyHost) return;
            try
            {
                await LobbyService.Instance.UpdateLobbyAsync(
                    _joinedLobby.Id,
                    new UpdateLobbyOptions
                    {
                        Data = new Dictionary<string, DataObject>
                        {
                            [playerId] = new DataObject(
                                DataObject.VisibilityOptions.Member,
                                nameof(JoinStatus.Accepted)
                            )
                        }
                    }
                );

                Debug.Log($"[GameLobby] Accepted player: {playerId}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] AcceptPlayer failed: {e.Message}");
            }
        }

        public async Task RejectPlayer(string playerId)
        {
            if (!IsLobbyHost) return;
            try
            {
                await LobbyService.Instance.UpdateLobbyAsync(
                    _joinedLobby.Id,
                    new UpdateLobbyOptions
                    {
                        Data = new Dictionary<string, DataObject>
                        {
                            [playerId] = new DataObject(
                                DataObject.VisibilityOptions.Member,
                                nameof(JoinStatus.Rejected)
                            )
                        }
                    }
                );

                await Task.Delay((int)(PollInterval * 2 * 1000));
                await LobbyService.Instance.RemovePlayerAsync(_joinedLobby.Id, playerId);

                Debug.Log($"[GameLobby] Rejected and removed player: {playerId}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] RejectPlayer failed: {e.Message}");
            }
        }

        public async Task RequestToJoin(string lobbyCode)
        {
            try
            {
                _joinedLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(
                    lobbyCode,
                    new JoinLobbyByCodeOptions { Player = CreateLocalPlayer() }
                );

                // Write Pending to own player data - clients are allowed to write their own data
                string localId = AuthenticationService.Instance.PlayerId;
                await LobbyService.Instance.UpdatePlayerAsync(
                    _joinedLobby.Id,
                    localId,
                    new UpdatePlayerOptions
                    {
                        Data = new Dictionary<string, PlayerDataObject>
                        {
                            [JoinStatusKey] = new PlayerDataObject(
                                PlayerDataObject.VisibilityOptions.Member,
                                nameof(JoinStatus.Pending)
                            )
                        }
                    }
                );

                _isPolling = true;
                Debug.Log("[GameLobby] Join request sent. Waiting for host response...");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] RequestToJoin failed: {e.Message}");
            }
        }

        private void HandlePolling()
        {
            if (!_isPolling || _joinedLobby == null) return;

            _pollTimer -= Time.deltaTime;
            if (_pollTimer > 0f) return;

            _pollTimer = PollInterval;
            _ = PollLobby();
        }

        private async Task PollLobby()
        {
            try
            {
                _joinedLobby = await LobbyService.Instance.GetLobbyAsync(_joinedLobby.Id);

                if (IsLobbyHost)
                    CheckForPendingPlayers();
                else
                    CheckOwnJoinStatus();
            }
            catch (LobbyServiceException e)
            {
                if (e.Reason == LobbyExceptionReason.LobbyNotFound)
                {
                    _isPolling = false;
                    _joinedLobby = null;
                    onJoinRejected?.Invoke();
                }
            }
        }

        private void CheckForPendingPlayers()
        {
            foreach (var player in _joinedLobby.Players)
            {
                if (player.Id == AuthenticationService.Instance.PlayerId) continue;
                if (_handledRequests.Contains(player.Id)) continue;

                if (player.Data != null &&
                    player.Data.TryGetValue(JoinStatusKey, out var statusData) &&
                    statusData.Value == nameof(JoinStatus.Pending))
                {
                    string playerName = player.Data.TryGetValue(PlayerNameKey, out var nameData)
                        ? nameData.Value
                        : "Unknown";

                    _handledRequests.Add(player.Id);

                    onJoinRequestReceived?.Invoke(new JoinRequest
                    {
                        PlayerId = player.Id,
                        PlayerName = playerName
                    });
                }
            }
        }

        private async void CheckOwnJoinStatus()
        {
            string localId = AuthenticationService.Instance.PlayerId;

            if (_joinedLobby.Data == null) return;
            if (!_joinedLobby.Data.TryGetValue(localId, out var statusData)) return;

            if (statusData.Value == nameof(JoinStatus.Accepted))
            {
                _isPolling = false;
                await ConnectAsClient();
                onJoinAccepted?.Invoke();
            }
            else if (statusData.Value == nameof(JoinStatus.Rejected))
            {
                _isPolling = false;
                onJoinRejected?.Invoke();
            }
        }

        private async Task ConnectAsClient()
        {
            try
            {
                string relayJoinCode = _joinedLobby.Data[RelayJoinCodeKey].Value;

                JoinAllocation joinAllocation = await JoinRelay(relayJoinCode);
                if (joinAllocation == null) return;

                NetworkManager.Singleton
                    .GetComponent<UnityTransport>()
                    .SetRelayServerData(joinAllocation.ToRelayServerData("wss"));

                NetworkManager.Singleton.StartClient();
                
                ClientSceneHandler.Instance.RegisterSceneEvents();

                Debug.Log("[GameLobby] NGO client started - connecting to host.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] ConnectAsClient failed: {e.Message}");
            }
        }

        public async Task LeaveLobby()
        {
            if (_joinedLobby == null) return;
            try
            {
                _isPolling = false;
                NetworkManager.Singleton.Shutdown();

                await LobbyService.Instance.RemovePlayerAsync(
                    _joinedLobby.Id,
                    AuthenticationService.Instance.PlayerId
                );

                _joinedLobby = null;
                Debug.Log("[GameLobby] Left lobby.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] LeaveLobby failed: {e.Message}");
            }
        }

        public async Task KickPlayer(string playerId)
        {
            if (!IsLobbyHost) return;
            try
            {
                await LobbyService.Instance.RemovePlayerAsync(_joinedLobby.Id, playerId);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] KickPlayer failed: {e.Message}");
            }
        }

        public async Task DeleteLobby()
        {
            if (_joinedLobby == null) return;
            try
            {
                _isPolling = false;
                NetworkManager.Singleton.Shutdown();
                await LobbyService.Instance.DeleteLobbyAsync(_joinedLobby.Id);
                _joinedLobby = null;
                Debug.Log("[GameLobby] Lobby deleted.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] DeleteLobby failed: {e.Message}");
            }
        }

        private Player CreateLocalPlayer()
        {
            return new Player
            {
                Data = new Dictionary<string, PlayerDataObject>
                {
                    [PlayerNameKey] = new PlayerDataObject(
                        PlayerDataObject.VisibilityOptions.Member,
                        _playerName
                    )
                }
            };
        }

        private async Task<Allocation> AllocateRelay()
        {
            try
            {
                return await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] AllocateRelay failed: {e.Message}");
                return null;
            }
        }

        private async Task<string> GetRelayJoinCode(Allocation allocation)
        {
            try
            {
                return await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] GetRelayJoinCode failed: {e.Message}");
                return null;
            }
        }

        private async Task<JoinAllocation> JoinRelay(string joinCode)
        {
            try
            {
                return await RelayService.Instance.JoinAllocationAsync(joinCode);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] JoinRelay failed: {e.Message}");
                return null;
            }
        }

        private void HandleHeartbeat()
        {
            if (!IsLobbyHost) return;
            _heartbeatTimer -= Time.deltaTime;
            if (_heartbeatTimer > 0f) return;
            _heartbeatTimer = HeartbeatInterval;
            LobbyService.Instance.SendHeartbeatPingAsync(_joinedLobby.Id);
        }

        public void DebugLobby()
        {
            if (_joinedLobby != null)
                Debug.Log($"Lobby: {_joinedLobby.Name} | Code: {_joinedLobby.LobbyCode} | Players: {_joinedLobby.Players.Count}/{_joinedLobby.MaxPlayers}");
            else
                Debug.Log("Not in a lobby.");
        }
    }
}