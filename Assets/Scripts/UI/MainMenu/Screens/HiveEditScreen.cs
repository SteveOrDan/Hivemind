using SaveAndLoad;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class HiveEditScreen : ScreenUI
    {
        [Header("Input fields")] [SerializeField]
        private TMP_InputField hiveNameInput;

        [Header("Buttons")] [SerializeField] private Button confirmButton;

        [SerializeField] private Button cancelButton;

        public HiveSummary Hive { get; set; }

        private void Awake()
        {
            confirmButton.onClick.AddListener(OnConfirm);
            cancelButton.onClick.AddListener(OnCancel);
        }

        private void OnDestroy()
        {
            confirmButton.onClick.RemoveListener(OnConfirm);
            cancelButton.onClick.RemoveListener(OnCancel);
        }

        public override void Open()
        {
            base.Open();

            hiveNameInput.text = Hive.name;
        }

        private void OnConfirm()
        {
            var hiveName = hiveNameInput.text.Trim();

            if (string.IsNullOrEmpty(hiveName))
            {
                Debug.LogWarning("[HiveFormScreen] Hive name cannot be empty.");

                return;
            }

            var gameData = SaveAndLoadSystem.Service.LoadGameData(Hive.id);
            if (gameData != null)
            {
                gameData.name = hiveName;
                SaveAndLoadSystem.Service.SaveGameData(gameData);
            }

            Hive.name = hiveName;
            SaveAndLoadSystem.Service.UpdateSummary(Hive);

            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }

        private void OnCancel()
        {
            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }
    }
}