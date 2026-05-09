using System.Collections.Generic;
using TMPro;
using UI.Loading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Network
{
    public class NetworkUI : MonoBehaviour
    {
        [Header("HostUI")]
        [SerializeField] private TextMeshProUGUI roomCodeLabel;

        [SerializeField] private GameObject requestPanel;
        [SerializeField] private TextMeshProUGUI requesterNameLabel;
        
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button rejectButton;

        [Header("ClientUI")]
        [SerializeField] private Button requestButton;
        [SerializeField] private TMP_InputField roomCodeInput;
        
        private string _pendingPlayerId;

        private void Awake()
        {
            acceptButton.onClick.AddListener(OnAccept);
            rejectButton.onClick.AddListener(OnReject);
            
            requestButton.onClick.AddListener(OnSendRequest);
        }

        private void OnEnable()
        {
            GameLobby.Instance.onJoinRequestReceived.AddListener(OnJoinRequestReceived);
            GameManager.Instance.onSessionStarted.AddListener(OnSessionStarted);
            GameManager.Instance.onSessionEnded.AddListener(OnSessionEnded);
        }

        private void OnDisable()
        {
            GameLobby.Instance.onJoinRequestReceived.RemoveListener(OnJoinRequestReceived);
            GameManager.Instance.onSessionStarted.RemoveListener(OnSessionStarted);
            GameManager.Instance.onSessionEnded.RemoveListener(OnSessionEnded);
        }

        private void OnDestroy()
        {
            acceptButton.onClick.RemoveListener(OnAccept);
            rejectButton.onClick.RemoveListener(OnReject);
            
            requestButton.onClick.RemoveListener(OnSendRequest);
        }

        private void Start()
        {
            requestPanel.SetActive(false);
            roomCodeLabel.text = "";
        }

        private void OnSessionStarted() // Used in: Start game as host
        {
            if (!NetworkManager.Singleton.IsHost) return;

            roomCodeLabel.text = $"Code: {GameLobby.Instance.LobbyCode}";
        }

        private void OnSessionEnded()
        {
            roomCodeLabel.text = "";
            HideRequestPanel();
        }

        private void OnJoinRequestReceived(JoinRequest request)
        {
            _pendingPlayerId = request.PlayerId;
            requesterNameLabel.text = $"{request.PlayerName} wants to join";
            requestPanel.SetActive(true);
        }

        private void OnAccept()
        {
            _ = GameLobby.Instance.AcceptPlayer(_pendingPlayerId);
            HideRequestPanel();

            var connectTask = new ManualNetworkTask();
            var mergingTask = new LoadableTask(HiveLoader.Instance);

            LoadingScreen.Instance.BeginLoadingProcess(new List<ILoadingTask> { connectTask, mergingTask });

            UnityAction<ulong> onConn = null;
            onConn = (_) => {
                connectTask.Complete();
                NetworkSessionMonitor.Instance.onPlayerConnected.RemoveListener(onConn);
            };
            NetworkSessionMonitor.Instance.onPlayerConnected.AddListener(onConn);
        }

        private void OnReject()
        {
            _ = GameLobby.Instance.RejectPlayer(_pendingPlayerId);
            HideRequestPanel();
        }

        private void HideRequestPanel()
        {
            _pendingPlayerId = null;

            if (requesterNameLabel != null)
                requesterNameLabel.text = "";

            requestPanel.SetActive(false);
        }

        private async void OnSendRequest()
        {
            await GameManager.Instance.JoinFriendSession(roomCodeInput.text);
        }
    }
}