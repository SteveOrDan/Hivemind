using Input;
using SaveAndLoad;
using UI.MainMenu.Screens;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UI.MainMenu
{
    public class MainMenuUIManager : MonoBehaviour
    {
        [Header("Screen Panels")] [SerializeField]
        private ScreenUI mainMenuScreen;

        [SerializeField] private ScreenUI hiveSelectionScreen;
        [SerializeField] private ScreenUI hiveCreationScreen;
        [SerializeField] private HiveEditScreen hiveEditScreen;
        [SerializeField] private ScreenUI settingsScreen;

        private ScreenUI _currentScreen;
        private PlayerInputActions.MainMenuActions _menuActions;
        public static MainMenuUIManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            CloseAllScreens();

            ShowMainMenuScreen();
        }

        private void OnEnable()
        {
            _menuActions = InputManager.Instance.MainMenu;
            _menuActions.Back.performed += OnBack;
        }

        private void OnDisable()
        {
            _menuActions.Back.performed -= OnBack;
        }

        private void OnBack(InputAction.CallbackContext ctx)
        {
            _currentScreen.Back();
        }

        public void ShowMainMenuScreen()
        {
            SwitchTo(mainMenuScreen);
        }

        public void ShowSettingsScreen()
        {
            SwitchTo(settingsScreen);
        }

        public void ShowHiveSelectionScreen()
        {
            SwitchTo(hiveSelectionScreen);
        }

        public void ShowCreateHiveScreen()
        {
            SwitchTo(hiveCreationScreen);
        }

        public void ShowEditHiveScreen(HiveSummary hive)
        {
            hiveEditScreen.Hive = hive;
            SwitchTo(hiveEditScreen);
        }

        private void SwitchTo(ScreenUI target)
        {
            _currentScreen?.Close();
            _currentScreen = target;
            _currentScreen.Open();
        }

        // Only used at startup to ensure all screens are closed before showing the main menu
        private void CloseAllScreens()
        {
            mainMenuScreen.Close();
            hiveSelectionScreen.Close();
            hiveCreationScreen.Close();
            hiveEditScreen.Close();
            settingsScreen.Close();
        }
    }
}