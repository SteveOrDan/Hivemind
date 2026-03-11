using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Network
{
    public class HostUI : MonoBehaviour
    {
        [SerializeField] private GameObject requestPanel;

        [SerializeField] private Button acceptButton;
        [SerializeField] private Button rejectButton;
        [SerializeField] private Button openRoomButton;
        [SerializeField] private Button closeRoomButton;

        [SerializeField] private TextMeshProUGUI roomCodeLabel;
        [SerializeField] private TextMeshProUGUI requesterNameLabel;

        private string _pendingPlayerId;

        private void Awake()
        {
            acceptButton.onClick.AddListener(OnAccept);
            rejectButton.onClick.AddListener(OnReject);
            openRoomButton.onClick.AddListener(OnOpenRoom);
            closeRoomButton.onClick.AddListener(OnCloseRoom);
        }

        private void OnEnable()
        {
            GameLobby.Instance.onJoinRequestReceived.AddListener(OnJoinRequestReceived);
        }

        private void OnDisable()
        {
            GameLobby.Instance.onJoinRequestReceived.RemoveListener(OnJoinRequestReceived);
        }

        private void OnDestroy()
        {
            acceptButton.onClick.RemoveListener(OnAccept);
            rejectButton.onClick.RemoveListener(OnReject);
            openRoomButton.onClick.RemoveListener(OnOpenRoom);
            closeRoomButton.onClick.RemoveListener(OnCloseRoom);
        }

        private void Start()
        {
            requestPanel.SetActive(false);
            roomCodeLabel.text = "";
        }

        private async void OnOpenRoom()
        {
            string code = await GameLobby.Instance.OpenRoom();
            
            if (code != null)
            {
                roomCodeLabel.text = $"Room code: {code}";
                openRoomButton.interactable = false;
                closeRoomButton.interactable = true;
            }
        }

        private async void OnCloseRoom()
        {
            await GameLobby.Instance.CloseRoom();
            roomCodeLabel.text = "";
            openRoomButton.interactable = true;
            closeRoomButton.interactable = false;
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
        }

        private void OnReject()
        {
            _ = GameLobby.Instance.RejectPlayer(_pendingPlayerId);
            HideRequestPanel();
        }

        private void HideRequestPanel()
        {
            _pendingPlayerId = null;
            requesterNameLabel.text = "";
            requestPanel.SetActive(false);
        }
    }
}