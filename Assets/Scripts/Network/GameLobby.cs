using System;
using System.Collections.Generic;
using System.Linq;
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
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace Network
{

    public class JoinRequest
    {
        public string PlayerId;
        public string PlayerName;
    }

    public class GameLobby : MonoBehaviour
    {
        private const int MaxPlayers = 4;
        private const string PlayerNamePrefsKey = "PlayerName";
        private const string RelayJoinCodeKey = "RelayJoinCode";
        private const string PlayerNameKey = "PlayerName";
        private const string AcceptedValue = "Accepted";
        private const float HeartbeatInterval = 15f;
        private const float PollInterval = 2f;

        // About 25 seconds. Counted in polls, so time spent in a paused browser tab is not held against the host
        private const int MaxAnswerPolls = 12;

        // A guest who has not connected after this many seconds closed the page: their place is freed
        private const float AbsentTimeout = 120f;

        // HOST only - fires when a pending player is waiting for approval
        [HideInInspector] public UnityEvent<JoinRequest> onJoinRequestReceived;

        // CLIENT only - fires when the host accepts this player.
        [HideInInspector] public UnityEvent onJoinAccepted;

        // CLIENT only - fires when the host rejects this player
        [HideInInspector] public UnityEvent onJoinRejected;

        private readonly Dictionary<ulong, string> _clientToLobbyId = new();
        private readonly Dictionary<string, float> _requestTimes = new(); // HOST only - when each guest asked
        private int _answerPollsLeft;
        private float _heartbeatTimer;
        private bool _isPolling;

        private string _playerName;
        private float _pollTimer;
        private Task<bool> _signInTask;
        public static GameLobby Instance { get; private set; }

        public Lobby JoinedLobby { get; private set; }

        public string LobbyCode => JoinedLobby?.LobbyCode;
        public bool IsInLobby => JoinedLobby != null;

        public bool HasGuests =>
            NetworkManager.Singleton.IsHost &&
            NetworkManager.Singleton.ConnectedClientsIds.Count > 1;

        private bool IsLobbyHost =>
            JoinedLobby != null &&
            JoinedLobby.HostId == AuthenticationService.Instance.PlayerId;

        public string PlayerName
        {
            get => _playerName;
            set
            {
                _playerName = value;
                PlayerPrefs.SetString(PlayerNamePrefsKey, _playerName);
            }
        }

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
            _ = EnsureSignedIn();
        }

        // Waits for a sign-in already in progress, or retries one that failed (e.g. started offline) or expired
        private Task<bool> EnsureSignedIn()
        {
            if (_signInTask == null || (_signInTask.IsCompleted &&
                                        (!_signInTask.Result || !AuthenticationService.Instance.IsAuthorized)))
                _signInTask = InitializeUnityAuthentication();

            return _signInTask;
        }

        private void Update()
        {
            HandleHeartbeat();
            HandlePolling();
        }

        private async Task<bool> InitializeUnityAuthentication()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    var options = new InitializationOptions();
                    options.SetProfile(Random.Range(0, 100000).ToString());

                    await UnityServices.InitializeAsync(options);
                }

                if (!AuthenticationService.Instance.IsAuthorized)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();

                Debug.Log($"[GameLobby] Signed in as {AuthenticationService.Instance.PlayerId}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] Auth failed: {e.Message}");
                return false;
            }
        }

        public async Task<bool> CreateLobby(string lobbyName)
        {
            try
            {
                if (!await EnsureSignedIn()) return false;

                var allocation = await AllocateRelay();
                if (allocation == null) return false;

                var relayJoinCode = await GetRelayJoinCode(allocation);
                if (relayJoinCode == null) return false;

                onRelayCreated?.Invoke();

                var finalLobbyName = string.IsNullOrWhiteSpace(lobbyName) ? "Unnamed Hive" : lobbyName;

                JoinedLobby = await LobbyService.Instance.CreateLobbyAsync(
                    finalLobbyName,
                    MaxPlayers,
                    new CreateLobbyOptions
                    {
                        IsPrivate = false,
                        Data = new Dictionary<string, DataObject>
                        {
                            [RelayJoinCodeKey] = new(
                                DataObject.VisibilityOptions.Member,
                                relayJoinCode
                            )
                        }
                    }
                );

                onLobbyCreated?.Invoke();

                NetworkManager.Singleton
                    .GetComponent<UnityTransport>()
                    .SetRelayServerData(allocation.ToRelayServerData("wss"));

                if (!NetworkManager.Singleton.StartHost()) throw new Exception("StartHost failed");

                onHostStarted?.Invoke();

                NetworkManager.Singleton.SceneManager.SetClientSynchronizationMode(LoadSceneMode.Additive);
                NetworkManager.Singleton.SceneManager.PostSynchronizationSceneUnloading = false;

                _isPolling = true;

                Debug.Log($"[GameLobby] Session started. Code: {JoinedLobby.LobbyCode}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] CreateLobby failed: {e.Message}");
                await ShutdownSession();
                return false;
            }
        }

        public async Task AcceptPlayer(string playerId)
        {
            if (!IsLobbyHost) return;
            try
            {
                await LobbyService.Instance.UpdateLobbyAsync(
                    JoinedLobby.Id,
                    new UpdateLobbyOptions
                    {
                        Data = new Dictionary<string, DataObject>
                        {
                            [playerId] = new(
                                DataObject.VisibilityOptions.Member,
                                AcceptedValue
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
                // The guest sees they are no longer in the lobby, and is free to ask again
                await LobbyService.Instance.RemovePlayerAsync(JoinedLobby.Id, playerId);

                Debug.Log($"[GameLobby] Rejected player: {playerId}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] RejectPlayer failed: {e.Message}");
            }
        }

        public async Task<bool> RequestToJoin(string lobbyCode) // Used in: Join friend as client
        {
            try
            {
                if (!await EnsureSignedIn()) return false;

                // Being in the lobby without being accepted is the join request
                JoinedLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(
                    lobbyCode,
                    new JoinLobbyByCodeOptions { Player = CreateLocalPlayer() }
                );

                _answerPollsLeft = MaxAnswerPolls;
                _isPolling = true;

                Debug.Log("[GameLobby] Join request sent. Waiting for host response...");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] RequestToJoin failed: {e.Message}");
                return false;
            }
        }

        public async Task ShutdownSession()
        {
            _isPolling = false;
            _requestTimes.Clear();
            _clientToLobbyId.Clear();

            NetworkSessionMonitor.Instance.IsShuttingDown = true;
            NetworkManager.Singleton.Shutdown();
            NetworkSessionMonitor.Instance.IsShuttingDown = false;

            if (JoinedLobby == null) return;

            // Cleared before the request: a slow reply could arrive when a new lobby is already open
            var lobbyId = JoinedLobby.Id;
            var wasHost = IsLobbyHost;
            JoinedLobby = null;

            try
            {
                if (wasHost)
                    await LobbyService.Instance.DeleteLobbyAsync(lobbyId);
                else
                    await LobbyService.Instance.RemovePlayerAsync(
                        lobbyId,
                        AuthenticationService.Instance.PlayerId
                    );
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] ShutdownSession failed: {e.Message}");
            }

            Debug.Log("[GameLobby] Session shut down.");
        }

        public async Task LeaveLobby()
        {
            await ShutdownSession();
        }

        public async Task DeleteLobby()
        {
            await ShutdownSession();
        }

        public void RegisterClientLobbyId(ulong clientId, string lobbyPlayerId)
        {
            _clientToLobbyId[clientId] = lobbyPlayerId;
        }

        public async Task KickPlayer(ulong clientId)
        {
            if (!IsLobbyHost) return;
            if (!_clientToLobbyId.TryGetValue(clientId, out var lobbyPlayerId)) return;
            try
            {
                _clientToLobbyId.Remove(clientId);
                await LobbyService.Instance.RemovePlayerAsync(JoinedLobby.Id, lobbyPlayerId);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] KickPlayer failed: {e.Message}");
            }
        }

        private void HandlePolling()
        {
            if (!_isPolling || JoinedLobby == null) return;

            _pollTimer -= Time.unscaledDeltaTime;
            if (_pollTimer > 0f) return;

            _pollTimer = PollInterval;

            // The host never answered: same as a rejection, go back to hosting our own hive
            if (!IsLobbyHost && _answerPollsLeft-- <= 0)
            {
                _isPolling = false;
                onJoinRejected?.Invoke();
                return;
            }

            _ = PollLobby();
        }

        private async Task PollLobby()
        {
            try
            {
                var lobby = await LobbyService.Instance.GetLobbyAsync(JoinedLobby.Id);
                if (!_isPolling) return; // we left this lobby while waiting for the reply

                JoinedLobby = lobby;

                if (IsLobbyHost)
                    CheckForPendingPlayers();
                else
                    CheckOwnJoinStatus();
            }
            catch (LobbyServiceException e)
            {
                if (_isPolling && e.Reason is LobbyExceptionReason.LobbyNotFound or LobbyExceptionReason.Forbidden)
                {
                    _isPolling = false;
                    JoinedLobby = null;
                    onJoinRejected?.Invoke();
                }
            }
        }

        private void CheckForPendingPlayers()
        {
            // Forget guests who left, so they can ask again
            foreach (var id in _requestTimes.Keys.Where(id => JoinedLobby.Players.All(p => p.Id != id)).ToList())
                _requestTimes.Remove(id);

            foreach (var player in JoinedLobby.Players)
            {
                if (player.Id == AuthenticationService.Instance.PlayerId) continue;

                if (_requestTimes.TryGetValue(player.Id, out var askedAt))
                {
                    if (Time.unscaledTime - askedAt > AbsentTimeout && !_clientToLobbyId.ContainsValue(player.Id))
                        _ = RejectPlayer(player.Id);

                    continue;
                }

                _requestTimes[player.Id] = Time.unscaledTime;

                // Accepted earlier in this lobby: they connect again without asking
                if (JoinedLobby.Data != null && JoinedLobby.Data.ContainsKey(player.Id)) continue;

                PlayerDataObject nameData = null;
                player.Data?.TryGetValue(PlayerNameKey, out nameData);

                onJoinRequestReceived?.Invoke(new JoinRequest
                {
                    PlayerId = player.Id,
                    PlayerName = nameData?.Value ?? "Unknown"
                });
            }
        }

        private async void CheckOwnJoinStatus()
        {
            var localId = AuthenticationService.Instance.PlayerId;

            // The host rejects a guest by removing them, see RejectPlayer
            if (JoinedLobby.Players == null || JoinedLobby.Players.All(p => p.Id != localId))
            {
                _isPolling = false;
                onJoinRejected?.Invoke();
                return;
            }

            if (JoinedLobby.Data == null || !JoinedLobby.Data.ContainsKey(localId)) return;

            _isPolling = false;

            if (await ConnectAsClient()) onJoinAccepted?.Invoke();
            else onJoinRejected?.Invoke(); // same recovery: go back to hosting our own hive
        }

        private async Task<bool> ConnectAsClient()
        {
            try
            {
                var relayJoinCode = JoinedLobby.Data[RelayJoinCodeKey].Value;

                var joinAllocation = await JoinRelay(relayJoinCode);
                if (joinAllocation == null) return false;

                NetworkManager.Singleton
                    .GetComponent<UnityTransport>()
                    .SetRelayServerData(joinAllocation.ToRelayServerData("wss"));

                if (!NetworkManager.Singleton.StartClient()) return false;

                Debug.Log("[GameLobby] NGO client started - connecting to host.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] ConnectAsClient failed: {e.Message}");
                return false;
            }
        }

        private Player CreateLocalPlayer()
        {
            return new Player
            {
                Data = new Dictionary<string, PlayerDataObject>
                {
                    [PlayerNameKey] = new(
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
            _heartbeatTimer -= Time.unscaledDeltaTime;
            if (_heartbeatTimer > 0f) return;
            _heartbeatTimer = HeartbeatInterval;
            LobbyService.Instance.SendHeartbeatPingAsync(JoinedLobby.Id);
        }

        #region Loading Events

        [HideInInspector] public UnityEvent onRelayCreated = new();
        [HideInInspector] public UnityEvent onLobbyCreated = new();
        [HideInInspector] public UnityEvent onHostStarted = new();

        #endregion
    }
}