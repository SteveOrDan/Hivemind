using System.Collections.Generic;
using TMPro;
using UI.Loading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Network
{
    public class NetworkUI : MonoBehaviour
    {
        [Header("Host UI")] [Tooltip("TextMeshPro label that displays the room code (host-side).")] [SerializeField]
        private TextMeshProUGUI roomCodeLabel;

        [Tooltip("GameObject containing the accept/reject buttons and requester name label. " +
                 "Active when there is a pending join request, inactive otherwise.")]
        [SerializeField]
        private GameObject requestPanel;

        [Tooltip("TextMeshPro label showing the name of the player currently requesting to join.")] [SerializeField]
        private TextMeshProUGUI requesterNameLabel;

        [Tooltip("Button the host presses to accept the pending join request.")] [SerializeField]
        private Button acceptButton;

        [Tooltip("Button the host presses to reject the pending join request.")] [SerializeField]
        private Button rejectButton;

        [Header("Client UI")]
        [FormerlySerializedAs("requestButton")]
        [Tooltip("Button the client presses to send a join request using the room code in the input field.")]
        [SerializeField]
        private Button sendRequestButton;

        [Tooltip("Input field where the client types the room code before sending a join request.")] [SerializeField]
        private TMP_InputField roomCodeInput;

        [Header("Tabs")]
        [Tooltip("Reference to the NetworkTabsController (usually on this same GameObject). " +
                 "Used to enable / disable the Requests tab as join requests arrive or are handled.")]
        [SerializeField]
        private NetworkTabsController tabsController;

        private string _pendingPlayerId;

        private void Awake()
        {
            acceptButton.onClick.AddListener(OnAccept);
            rejectButton.onClick.AddListener(OnReject);

            sendRequestButton.onClick.AddListener(OnSendRequest);
        }

        private void Start()
        {
            requestPanel.SetActive(false);
            roomCodeLabel.text = "";

            // No pending requests yet — Requests tab starts unavailable.
            if (tabsController != null)
                tabsController.SetRequestsAvailable(false);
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

            sendRequestButton.onClick.RemoveListener(OnSendRequest);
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

            if (tabsController != null)
                tabsController.CloseAllTabs();
        }

        private void OnJoinRequestReceived(JoinRequest request)
        {
            _pendingPlayerId = request.PlayerId;
            requesterNameLabel.text = $"{request.PlayerName} wants to join";
            requestPanel.SetActive(true);

            if (tabsController != null)
                tabsController.SetRequestsAvailable(true);
        }

        private void OnAccept()
        {
            _ = GameLobby.Instance.AcceptPlayer(_pendingPlayerId);
            HideRequestPanel();

            var connectTask = new ManualNetworkTask();
            var mergingTask = new LoadableTask(HiveLoader.Instance);

            LoadingScreen.Instance.BeginLoadingProcess(new List<ILoadingTask> { connectTask, mergingTask });

            UnityAction<ulong> onConn = null;
            onConn = _ =>
            {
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

            if (tabsController != null)
                tabsController.SetRequestsAvailable(false);
        }

        private async void OnSendRequest()
        {
            await GameManager.Instance.JoinFriendSession(roomCodeInput.text);
        }
    }
}