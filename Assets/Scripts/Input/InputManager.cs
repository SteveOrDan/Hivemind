using UnityEngine;

namespace Input
{
    public enum InputContext
    {
        Game,
        Chat,
        MainMenu,
        Building,
        Furniture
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

        public PlayerInputActions.GameActions     Game     => _actions.Game;
        public PlayerInputActions.ChatActions     Chat     => _actions.Chat;
        public PlayerInputActions.MainMenuActions MainMenu => _actions.MainMenu;
        public PlayerInputActions.BuildingActions Building => _actions.Building;
        public PlayerInputActions.FurnitureActions Furniture => _actions.Furniture;

        [SerializeField] private InputContext _currentContext;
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
            _actions.Game.Disable();
            _actions.Chat.Disable();
            _actions.MainMenu.Disable();
            _actions.Building.Disable();
            _actions.Furniture.Disable();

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

                case InputContext.Building:
                    _actions.Building.Enable();
                    break;

                case InputContext.Furniture:
                    _actions.Furniture.Enable();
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