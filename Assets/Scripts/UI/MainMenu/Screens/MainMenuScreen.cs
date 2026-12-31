using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class MainMenuScreen : ScreenUI
    {
        [Header("Buttons")] [SerializeField] private Button playButton;

        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        private void Awake()
        {
            playButton.onClick.AddListener(OnPlayClicked);
            settingsButton.onClick.AddListener(OnSettingsClicked);
            quitButton.onClick.AddListener(OnQuitClicked);
            quitButton.gameObject.SetActive(Application.platform != RuntimePlatform.WebGLPlayer);
        }

        private void OnDestroy()
        {
            playButton.onClick.RemoveListener(OnPlayClicked);
            settingsButton.onClick.RemoveListener(OnSettingsClicked);
            quitButton.onClick.RemoveListener(OnQuitClicked);
        }

        private void OnPlayClicked()
        {
            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }

        private void OnSettingsClicked()
        {
            MainMenuUIManager.Instance.ShowSettingsScreen();
        }

        private void OnQuitClicked()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}