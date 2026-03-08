using System.Collections.Generic;
using Input;
using SaveAndLoad;
using UI.LoadingScreen;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class HiveSelectionScreen : ScreenUI
    {
        [Header("List")]
        [SerializeField] private Transform listContainer;
        [SerializeField] private GameObject hiveItemPrefab;

        [Header("Buttons")]
        [SerializeField] private Button playSelectedButton;
        [SerializeField] private Button createNewButton;
        [SerializeField] private Button editButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private Button backButton;

        [Header("Scene to load")]
        [SerializeField] private string gameSceneName = "TestGame";

        private IHiveService _hiveService;
        private readonly List<HiveListItem> _listItems = new ();
        private HiveListItem _selectedItem;

        private void Awake()
        {
            _hiveService = SaveAndLoadSystem.Service;
            
            playSelectedButton.onClick.AddListener(OnPlaySelected);
            createNewButton.onClick.AddListener(OnCreateNew);
            editButton.onClick.AddListener(OnEdit);
            deleteButton.onClick.AddListener(OnDelete);
            backButton.onClick.AddListener(OnBack);
        }

        private void OnDestroy()
        {
            playSelectedButton.onClick.RemoveListener(OnPlaySelected);
            createNewButton.onClick.RemoveListener(OnCreateNew);
            editButton.onClick.RemoveListener(OnEdit);
            deleteButton.onClick.RemoveListener(OnDelete);
            backButton.onClick.RemoveListener(OnBack);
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

        private void PlayGameWithHive(HiveSummary hive)
        {
            // TODO: Implement loading the hive data asynchronously to avoid potential freezes
            
            GameManager.Instance.currentHive = SaveAndLoadSystem.Service.LoadHiveData(hive.id);
            
            InputManager.Instance.SwitchContext(InputContext.Game);
            
            SceneLoader.Instance.LoadScene(gameSceneName);
        }

        private void OnCreateNew()
        {
            MainMenuUIManager.Instance.ShowCreateHiveScreen();
        }

        private void OnEdit()
        {
            if (_selectedItem == null) return;
            MainMenuUIManager.Instance.ShowEditHiveScreen();
        }

        private void OnDelete()
        {
            if (_selectedItem == null) return;

            // TODO: Add confirmation dialog before deletion
            
            _hiveService.DeleteHive(_selectedItem.Data.id);
            Refresh();
        }

        private void OnBack() => MainMenuUIManager.Instance.ShowMainMenuScreen();

        private void SpawnListItem(HiveSummary data)
        {
            var go = Instantiate(hiveItemPrefab, listContainer);
            var item = go.GetComponent<HiveListItem>();
            
            item.Initialise(data, OnItemSelected, PlayGameWithHive);
            _listItems.Add(item);
        }

        private void OnItemSelected(HiveListItem item)
        {
            if (_selectedItem != null)
            {
                _selectedItem.SetSelected(false);
            }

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
            {
                SpawnListItem(hive);
            }
        }

        private void ClearList()
        {
            foreach (var item in _listItems)
            {
                if (item != null)
                {
                    Destroy(item.gameObject);
                }
            }
            
            _listItems.Clear();
        }

        private void UpdateButtonStates()
        {
            bool hasSelection = _selectedItem != null;
            playSelectedButton.interactable = hasSelection;
            editButton.interactable = hasSelection;
            deleteButton.interactable = hasSelection;
        }
    }
}