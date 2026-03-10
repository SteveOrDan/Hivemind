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
using Random = UnityEngine.Random;

namespace Network
{
    public class GameLobby : MonoBehaviour
    {
        public static GameLobby Instance { get; private set; }
        
        private const int MaxPlayers = 4;
        private const string PlayerNamePrefsKey = "PlayerName";
        private const string RelayJoinCodeKey = "RelayJoinCode";
        private const string PlayerNameKey = "PlayerName";
        private const float HeartbeatInterval = 15f;

        private Lobby _joinedLobby;
        private float _heartbeatTimer;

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

                _joinedLobby = await LobbyService.Instance.CreateLobbyAsync(
                    lobbyName,
                    MaxPlayers,
                    new CreateLobbyOptions
                    {
                        IsPrivate = true,
                        Data = new Dictionary<string, DataObject>
                        {
                            [RelayJoinCodeKey] = new DataObject(DataObject.VisibilityOptions.Member, relayJoinCode)
                        }
                    }
                );

                NetworkManager.Singleton
                    .GetComponent<UnityTransport>()
                    .SetRelayServerData(allocation.ToRelayServerData("dtls"));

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

        public async Task RequestToJoin(string lobbyCode)
        {
            try
            {
                _joinedLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(
                    lobbyCode,
                    new JoinLobbyByCodeOptions { Player = CreateLocalPlayer() }
                );

                string relayJoinCode = _joinedLobby.Data[RelayJoinCodeKey].Value;
                JoinAllocation joinAllocation = await JoinRelay(relayJoinCode);
                
                if (joinAllocation == null) return;

                NetworkManager.Singleton
                    .GetComponent<UnityTransport>()
                    .SetRelayServerData(joinAllocation.ToRelayServerData("dtls"));

                NetworkManager.Singleton.StartClient();

                Debug.Log("[GameLobby] NGO client started, waiting for handshake.");
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameLobby] RequestToJoin failed: {e.Message}");
            }
        }

        public async Task LeaveLobby()
        {
            if (_joinedLobby == null) return;
            try
            {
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