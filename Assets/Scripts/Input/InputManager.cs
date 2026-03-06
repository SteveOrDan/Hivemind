using UnityEngine;

namespace Input
{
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

        public PlayerInputActions.DefaultActions Default => _actions.Default;
        public PlayerInputActions.ChatActions Chat => _actions.Chat;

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
            _actions.Default.Enable();
            _actions.Chat.Disable();
        }
        
        public void SwitchToChat()
        {
            _actions.Default.Disable();
            _actions.Chat.Enable();
        }

        public void SwitchToDefault()
        {
            _actions.Chat.Disable();
            _actions.Default.Enable();
        }

        private void OnDestroy() => _actions.Dispose();
    }
}
