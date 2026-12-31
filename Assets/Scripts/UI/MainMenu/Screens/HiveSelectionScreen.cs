using System.Collections.Generic;
using Input;
using Network;
using SaveAndLoad;
using UI.Loading;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class HiveSelectionScreen : ScreenUI
    {
        [Header("List")] [SerializeField] private Transform listContainer;

        [SerializeField] private GameObject hiveItemPrefab;

        [Header("Buttons")] [SerializeField] private Button playSelectedButton;

        [SerializeField] private Button createNewButton;
        [SerializeField] private Button editButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button backButton;
        private readonly List<HiveListItem> _listItems = new();

        private IHiveService _hiveService;
        private HiveListItem _selectedItem;
        private bool _confirmingDelete;

        private void Awake()
        {
            _hiveService = SaveAndLoadSystem.Service;

            playSelectedButton.onClick.AddListener(OnPlaySelected);
            createNewButton.onClick.AddListener(OnCreateNew);
            editButton.onClick.AddListener(OnEdit);
            deleteButton.onClick.AddListener(OnDelete);
            backButton.onClick.AddListener(Back);
        }

        private void OnDestroy()
        {
            playSelectedButton.onClick.RemoveListener(OnPlaySelected);
            createNewButton.onClick.RemoveListener(OnCreateNew);
            editButton.onClick.RemoveListener(OnEdit);
            deleteButton.onClick.RemoveListener(OnDelete);
            backButton.onClick.RemoveListener(Back);
        }

        public override void Open()
        {
            base.Open();

            Refresh();
        }

        private void OnPlaySelected()
        {
            if (_selectedItem == null) return;

            PlayGameWithHive(_selectedItem.Data);
        }

        private async void PlayGameWithHive(HiveSummary hive)
        {
            var tasks = new List<ILoadingTask>
            {
                new LoadableTask(HiveLoader.Instance),
                new EventTask(GameLobby.Instance.onRelayCreated),
                new EventTask(GameLobby.Instance.onLobbyCreated),
                new EventTask(GameLobby.Instance.onHostStarted)
            };

            LoadingScreen.Instance.BeginLoadingProcess(tasks);

            var gameData = SaveAndLoadSystem.Service.LoadGameData(hive.id);

            if (gameData == null)
            {
                LoadingScreen.Instance.Cancel("This hive's save file is missing or damaged.");
                return;
            }

            if (!await GameManager.Instance.StartHostSession(gameData))
            {
                LoadingScreen.Instance.Cancel("Could not connect. Check your internet and try again.");
                return;
            }

            InputManager.Instance.SwitchContext(InputContext.Game);
        }

        private void OnCreateNew()
        {
            MainMenuUIManager.Instance.ShowCreateHiveScreen();
        }

        private void OnEdit()
        {
            if (_selectedItem == null) return;
            MainMenuUIManager.Instance.ShowEditHiveScreen(_selectedItem.Data);
        }

        private void OnDelete()
        {
            if (_selectedItem == null) return;

            if (!_confirmingDelete)
            {
                SetConfirmingDelete(true);
                return;
            }

            _hiveService.DeleteHive(_selectedItem.Data.id);
            Refresh();
        }

        // Deleting cannot be undone, so it takes a second click on the button
        private void SetConfirmingDelete(bool confirming)
        {
            _confirmingDelete = confirming;
            if (_selectedItem != null) _selectedItem.SetDeleteWarning(confirming);
        }

        public override void Back()
        {
            MainMenuUIManager.Instance.ShowMainMenuScreen();
        }

        private void SpawnListItem(HiveSummary data)
        {
            var go = Instantiate(hiveItemPrefab, listContainer);
            var item = go.GetComponent<HiveListItem>();

            item.Initialise(data, OnItemSelected, PlayGameWithHive);
            _listItems.Add(item);
        }

        private void OnItemSelected(HiveListItem item)
        {
            SetConfirmingDelete(false);
            if (_selectedItem != null) _selectedItem.SetSelected(false);

            _selectedItem = item;
            _selectedItem.SetSelected(true);
            UpdateButtonStates();
        }

        private void Refresh()
        {
            ClearList();
            _selectedItem = null;
            _confirmingDelete = false;
            UpdateButtonStates();

            var hives = _hiveService.GetAllSummaries();

            foreach (var hive in hives) SpawnListItem(hive);
        }

        private void ClearList()
        {
            foreach (var item in _listItems)
                if (item != null)
                    Destroy(item.gameObject);

            _listItems.Clear();
        }

        private void UpdateButtonStates()
        {
            var hasSelection = _selectedItem != null;
            playSelectedButton.interactable = hasSelection;
            editButton.interactable = hasSelection;
            deleteButton.interactable = hasSelection;
        }
    }
}