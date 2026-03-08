using SaveAndLoad;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class HiveCreationScreen : ScreenUI
    {
        [Header("Input fields")]
        [SerializeField] private TMP_InputField hiveNameInput;

        [Header("Buttons")]
        [SerializeField] private Button createNewHiveButton;
        [SerializeField] private Button cancelButton;
        
        private IHiveService _hiveService;

        private void Awake()
        {
            _hiveService = SaveAndLoadSystem.Service;
            
            createNewHiveButton.onClick.AddListener(OnCreateNewHive);
            cancelButton.onClick.AddListener(OnCancel);
        }

        private void OnDestroy()
        {
            createNewHiveButton.onClick.RemoveListener(OnCreateNewHive);
            cancelButton.onClick.RemoveListener(OnCancel);
        }

        public override void Open()
        {
            base.Open();
            
            hiveNameInput.text = string.Empty;
        }

        private void OnCreateNewHive()
        {
            string hiveName = hiveNameInput.text.Trim();

            if (string.IsNullOrEmpty(hiveName))
            {
                Debug.LogWarning("[HiveFormScreen] Hive name cannot be empty.");
                
                return;
            }

            _hiveService.CreateHive(hiveName);

            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }

        private void OnCancel()
        {
            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }
    }
}