using UnityEngine;

namespace Input
{
    public enum InputContext
    {
        Game,
        Chat,
        MainMenu,
        CellEditMode,
        FurnitureEditMode,
        WorkbenchEditMode
    }

    public class InputManager : MonoBehaviour
    {
        private static InputManager _instance;
        public static InputManager Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindFirstObjectByType<InputManager>();
                return _instance;
            }
        }

        private PlayerInputActions _actions;

        public PlayerInputActions.GameActions Game => _actions.Game;
        public PlayerInputActions.ChatActions Chat => _actions.Chat;
        public PlayerInputActions.MainMenuActions MainMenu => _actions.MainMenu;
        public PlayerInputActions.EditModeActions EditMode => _actions.EditMode;
        public PlayerInputActions.CellEditModeActions CellEditMode => _actions.CellEditMode;
        public PlayerInputActions.FurnitureEditModeActions FurnitureEditMode => _actions.FurnitureEditMode;
        public PlayerInputActions.WorkbenchEditModeActions WorkbenchEditMode => _actions.WorkbenchEditMode;
        public PlayerInputActions.CameraActions Camera => _actions.Camera;
        

        private InputContext _currentContext;
        public InputContext CurrentContext => _currentContext;

        [SerializeField] private InputContext initialContext;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            _actions = new PlayerInputActions();
            SwitchContext(initialContext);
        }

        public void SwitchContext(InputContext newContext)
        {
            // Disable every map first
            Game.Disable();
            Chat.Disable();
            MainMenu.Disable();
            EditMode.Disable();
            CellEditMode.Disable();
            FurnitureEditMode.Disable();
            WorkbenchEditMode.Disable();
            Camera.Disable();

            switch (newContext)
            {
                case InputContext.Game:
                    Game.Enable();
                    Camera.Enable();
                    break;

                case InputContext.Chat:
                    Chat.Enable();
                    break;

                case InputContext.MainMenu:
                    MainMenu.Enable();
                    break;

                // FIX: For every edit sub-mode, also enable the shared EditMode map.
                // This ensures the E → ExitEditMode binding is always live while
                // the player is inside any part of the building system.
                case InputContext.CellEditMode:
                    EditMode.Enable();
                    CellEditMode.Enable();
                    Camera.Enable();
                    break;

                case InputContext.FurnitureEditMode:
                    EditMode.Enable();
                    FurnitureEditMode.Enable();
                    Camera.Enable();
                    break;

                case InputContext.WorkbenchEditMode:
                    EditMode.Enable();
                    WorkbenchEditMode.Enable();
                    Camera.Enable();
                    break;

                default:
                    Debug.LogError($"[InputManager] Unhandled context {newContext}");
                    break;
            }

            _currentContext = newContext;
        }

        private void OnDestroy() => _actions?.Dispose();
    }
}