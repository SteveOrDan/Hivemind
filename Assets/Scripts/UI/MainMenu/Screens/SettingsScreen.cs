using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class SettingsScreen : ScreenUI
    {
        [Header("Buttons")]
        [SerializeField] private Button saveButton;
        [SerializeField] private Button backButton;

        private void Awake()
        {
            backButton.onClick.AddListener(OnBackClicked);
        }

        private void OnEnable()
        {
            LoadSettings();
        }

        private void OnDestroy()
        {
            backButton.onClick.RemoveListener(OnBackClicked);
        }

        private void OnBackClicked()
        {
            SaveSettings();
            
            MainMenuUIManager.Instance.ShowMainMenuScreen();
        }

        private void LoadSettings()
        {
            // TODO: Implement settings loading logic
        }

        private void SaveSettings()
        {
            // TODO: Implement settings saving logic
        }
    }
}