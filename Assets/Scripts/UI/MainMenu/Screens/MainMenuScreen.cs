using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class MainMenuScreen : ScreenUI
    {
        [Header("Buttons")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        private void Awake()
        {
            playButton.onClick.AddListener(OnPlayClicked);
            joinButton.onClick.AddListener(OnJoinClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
            quitButton.onClick.AddListener(OnQuitClicked);
        }

        private void OnDestroy()
        {
            playButton.onClick.RemoveListener(OnPlayClicked);
            joinButton.onClick.RemoveListener(OnJoinClicked);
            settingsButton.onClick.RemoveListener(OnSettingsClicked);
            quitButton.onClick.RemoveListener(OnQuitClicked);
        }

        private void OnPlayClicked() => MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        private void OnJoinClicked() => MainMenuUIManager.Instance.ShowHiveJoinScreen();
        private void OnSettingsClicked() => MainMenuUIManager.Instance.ShowSettingsScreen();

        private void OnQuitClicked()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}