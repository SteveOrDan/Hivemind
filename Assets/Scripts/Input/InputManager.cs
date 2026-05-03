using UnityEngine;

namespace Input
{
    public enum InputContext
    {
        Game,
        Chat,
        MainMenu,
        EditMode,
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

        public PlayerInputActions.GameActions           Game           => _actions.Game;
        public PlayerInputActions.ChatActions           Chat           => _actions.Chat;
        public PlayerInputActions.MainMenuActions       MainMenu       => _actions.MainMenu;
        public PlayerInputActions.EditModeActions       EditMode       => _actions.EditMode;
        public PlayerInputActions.CellEditModeActions   CellEditMode   => _actions.CellEditMode;
        public PlayerInputActions.FurnitureEditModeActions FurnitureEditMode => _actions.FurnitureEditMode;
        public PlayerInputActions.WorkbenchEditModeActions WorkbenchEditMode => _actions.WorkbenchEditMode;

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
            _actions.Game.Disable();
            _actions.Chat.Disable();
            _actions.MainMenu.Disable();
            _actions.EditMode.Disable();
            _actions.CellEditMode.Disable();
            _actions.FurnitureEditMode.Disable();
            _actions.WorkbenchEditMode.Disable();

            switch (newContext)
            {
                case InputContext.Game:
                    _actions.Game.Enable();
                    break;

                case InputContext.Chat:
                    _actions.Chat.Enable();
                    break;

                case InputContext.MainMenu:
                    _actions.MainMenu.Enable();
                    break;

                case InputContext.EditMode:
                    _actions.EditMode.Enable();
                    break;

                // FIX: For every edit sub-mode, also enable the shared EditMode map.
                // This ensures the E → ExitEditMode binding is always live while
                // the player is inside any part of the building system.
                case InputContext.CellEditMode:
                    _actions.EditMode.Enable();
                    _actions.CellEditMode.Enable();
                    break;

                case InputContext.FurnitureEditMode:
                    _actions.EditMode.Enable();
                    _actions.FurnitureEditMode.Enable();
                    break;

                case InputContext.WorkbenchEditMode:
                    _actions.EditMode.Enable();
                    _actions.WorkbenchEditMode.Enable();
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