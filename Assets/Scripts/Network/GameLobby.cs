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
        private const int MaxPlayers = 4;
        private const string PlayerNamePrefsKey = "PlayerName";
        private const string RelayJoinCodeKey = "RelayJoinCode";

        private Lobby _joinedLobby;
        public Lobby JoinedLobby => _joinedLobby;
        
        private float _heartbeatTimer;
        private const float HeartbeatInterval = 15f;
        
        private bool IsLobbyHost => _joinedLobby != null && _joinedLobby.HostId == AuthenticationService.Instance.PlayerId;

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
            DontDestroyOnLoad(gameObject);
            
            InitializeUnityAuthentication();
            
            _playerName = PlayerPrefs.GetString(PlayerNamePrefsKey, "Player" + Random.Range(0, 1000));
        }

        private void Update()
        {
            HandleHeartbeat();
        }
        
        private void HandleHeartbeat()
        {
            if (IsLobbyHost)
            {
                _heartbeatTimer -= Time.deltaTime;
                
                if (_heartbeatTimer <= 0f)
                {
                    _heartbeatTimer = HeartbeatInterval;
                    
                    LobbyService.Instance.SendHeartbeatPingAsync(_joinedLobby.Id);
                }
            }
        }

        private async void InitializeUnityAuthentication()
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    InitializationOptions options = new InitializationOptions();
                    options.SetProfile(Random.Range(0, 100000).ToString());
                
                    await UnityServices.InitializeAsync(options);

                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }
            }
            catch (Exception e)
            {
                Debug.Log(e);
            }
            
        }

        private async Task<Allocation> AllocateRelay()
        {
            try
            {
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MaxPlayers - 1);

                return allocation;
            }
            catch (Exception e)
            {
                Debug.Log(e);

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
                Debug.Log(e);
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
                Debug.Log(e);
                return null;
            }
        }

        public async void CreateLobby(string lobbyName, bool isPrivate)
        {
            try
            {
                _joinedLobby = await LobbyService.Instance.CreateLobbyAsync(lobbyName, MaxPlayers,
                    new CreateLobbyOptions
                    {
                        IsPrivate = isPrivate
                    });

                Allocation allocation = await AllocateRelay();
                
                string relayJoinCode = await GetRelayJoinCode(allocation);

                await LobbyService.Instance.UpdateLobbyAsync(_joinedLobby.Id, new UpdateLobbyOptions
                {
                    Data = new Dictionary<string, DataObject>
                    {
                        { RelayJoinCodeKey, new DataObject(DataObject.VisibilityOptions.Member, relayJoinCode) }
                    }
                });
                
                NetworkManager.Singleton.GetComponent<UnityTransport>().SetRelayServerData(allocation.ToRelayServerData("dtls"));
            }
            catch (Exception e)
            {
                Debug.Log(e);
            }
        }
        
        public async void QuickJoinLobby()
        {
            try
            {
                _joinedLobby = await LobbyService.Instance.QuickJoinLobbyAsync();

                string relayJoinCode = _joinedLobby.Data[RelayJoinCodeKey].Value;
                
                JoinAllocation joinAllocation = await JoinRelay(relayJoinCode);
                
                NetworkManager.Singleton.GetComponent<UnityTransport>().SetRelayServerData(joinAllocation.ToRelayServerData("dtls"));
                
                // Start client
                
            }
            catch (Exception e)
            {
                Debug.Log(e);
            }
        }

        public async void JoinLobbyWithCode(string lobbyCode)
        {
            try
            {
                _joinedLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(lobbyCode);
                
                string relayJoinCode = _joinedLobby.Data[RelayJoinCodeKey].Value;
                
                JoinAllocation joinAllocation = await JoinRelay(relayJoinCode);
                
                NetworkManager.Singleton.GetComponent<UnityTransport>().SetRelayServerData(joinAllocation.ToRelayServerData("dtls"));
                
                // Start client
            }
            catch (Exception e)
            {
                Debug.Log(e);
            }
        }

        public async void LeaveLobby()
        {
            if (_joinedLobby != null)
            {
                try
                {
                    await LobbyService.Instance.RemovePlayerAsync(_joinedLobby.Id, AuthenticationService.Instance.PlayerId);
                    _joinedLobby = null;
                }
                catch (Exception e)
                {
                    Debug.Log(e);
                }
            }
        }
        
        public async void KickPlayer(string playerId)
        {
            if (IsLobbyHost)
            {
                try
                {
                    await LobbyService.Instance.RemovePlayerAsync(_joinedLobby.Id, playerId);
                }
                catch (Exception e)
                {
                    Debug.Log(e);
                }
            }
        }
        
        public async void DeleteLobby()
        {
            if (_joinedLobby != null)
            {
                try
                {
                    await LobbyService.Instance.DeleteLobbyAsync(_joinedLobby.Id);
                    _joinedLobby = null;
                }
                catch (Exception e)
                {
                    Debug.Log(e);
                }
            }
        }

        private async void ListLobbies()
        {
            try
            {
                QueryLobbiesOptions options = new QueryLobbiesOptions
                {
                    Filters =
                    {
                        new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT)
                    }
                };
                
                QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(options);
                
                foreach (Lobby lobby in response.Results)
                {
                    Debug.Log($"Lobby: {lobby.Name} - Code: {lobby.LobbyCode} - Players: {lobby.Players.Count}/{lobby.MaxPlayers}");
                }
            }
            catch (Exception e)
            {
                Debug.Log(e);
            }
        }

        public void DebugLobby()
        {
            if (_joinedLobby != null)
            {
                Debug.Log($"Joined Lobby: {_joinedLobby.Name}\n" +
                          $"Code: {_joinedLobby.LobbyCode}");
            }
            else
            {
                Debug.Log("Not joined to any lobby.");
            }
        }
    }
}
