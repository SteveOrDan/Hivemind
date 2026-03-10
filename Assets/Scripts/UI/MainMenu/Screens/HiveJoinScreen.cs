using System.Collections.Generic;
using Network;
using SaveAndLoad;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class HiveJoinScreen : ScreenUI
    {
        [Header("List")]
        [SerializeField] private Transform listContainer;
        [SerializeField] private GameObject hiveItemPrefab;

        [Header("Buttons")]
        [SerializeField] private Button requestJoinButton;
        [SerializeField] private Button backButton;

        [Header("Input field")]
        [SerializeField] private TMP_InputField codeInputField;

        [Header("Status")]
        [SerializeField] private TMP_Text statusText;

        [Header("Scene to load")]
        [SerializeField] private string gameSceneName = "TestGame";

        private IHiveService _hiveService;
        private readonly List<HiveListItem> _listItems = new();
        private HiveListItem _selectedItem;
        private bool _isPending;

        private void Awake()
        {
            _hiveService = SaveAndLoadSystem.Service;

            requestJoinButton.onClick.AddListener(OnRequestJoinClicked);
            backButton.onClick.AddListener(OnBack);
        }

        private void OnEnable()
        {
            ConnectionHandshake.Instance.onJoinAccepted.AddListener(OnJoinAccepted);
            ConnectionHandshake.Instance.onJoinRejected.AddListener(OnJoinRejected);
        }

        private void OnDisable()
        {
            ConnectionHandshake.Instance.onJoinAccepted.RemoveListener(OnJoinAccepted);
            ConnectionHandshake.Instance.onJoinRejected.RemoveListener(OnJoinRejected);
        }

        private void OnDestroy()
        {
            requestJoinButton.onClick.RemoveListener(OnRequestJoinClicked);
            backButton.onClick.RemoveListener(OnBack);
        }

        public override void Open()
        {
            base.Open();
            
            SetPendingState(false);
            SetStatus("");
            Refresh();
        }

        private void OnRequestJoinClicked()
        {
            if (_selectedItem == null) return;
            
            RequestJoin(_selectedItem.Data);
        }

        private void RequestJoin(HiveSummary hive)
        {
            string code = codeInputField.text.Trim().ToUpper();

            if (string.IsNullOrEmpty(code))
            {
                SetStatus("Please enter a room code.");
                return;
            }

            GameManager.Instance.currentHive = SaveAndLoadSystem.Service.LoadHiveData(hive.id);

            SetPendingState(true);
            SetStatus("Waiting for host to respond...");

            _ = GameLobby.Instance.RequestToJoin(code);
        }

        private void OnJoinAccepted()
        {
            SetStatus("Accepted! Syncing hive...");

            // Send our hive data to the host before loading the scene.
            // HiveSyncManager will trigger the scene load once the sync is complete.
            HiveSyncManager.Instance.SendHiveToHost(GameManager.Instance.currentHive, gameSceneName);
        }

        private void OnJoinRejected()
        {
            GameManager.Instance.currentHive = null;
            SetPendingState(false);
            SetStatus("Request was rejected by the host.");
        }

        private void SetPendingState(bool isPending)
        {
            _isPending = isPending;
            requestJoinButton.interactable = !isPending && _selectedItem != null;
            backButton.interactable = !isPending;
            codeInputField.interactable = !isPending;
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;
        }

        private void OnBack() => MainMenuUIManager.Instance.ShowMainMenuScreen();

        private void SpawnListItem(HiveSummary data)
        {
            var go = Instantiate(hiveItemPrefab, listContainer);
            var item = go.GetComponent<HiveListItem>();

            item.Initialise(data, OnItemSelected, RequestJoin);
            _listItems.Add(item);
        }

        private void OnItemSelected(HiveListItem item)
        {
            if (_selectedItem != null)
                _selectedItem.SetSelected(false);

            _selectedItem = item;
            _selectedItem.SetSelected(true);
            UpdateButtonStates();
        }

        private void Refresh()
        {
            ClearList();
            _selectedItem = null;
            UpdateButtonStates();

            var hives = _hiveService.GetAllSummaries();
            foreach (var hive in hives)
                SpawnListItem(hive);
        }

        private void ClearList()
        {
            foreach (var item in _listItems)
            {
                if (item != null)
                    Destroy(item.gameObject);
            }
            _listItems.Clear();
        }

        private void UpdateButtonStates()
        {
            requestJoinButton.interactable = _selectedItem != null && !_isPending;
        }
    }
}
