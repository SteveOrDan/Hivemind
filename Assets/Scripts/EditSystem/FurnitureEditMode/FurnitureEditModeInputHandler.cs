using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeInputHandler : MonoBehaviour, IEditModeInputHandler
    {
        // --- Public API ----------------------------------------------------------------------------------------------
        
        public static FurnitureEditModeInputHandler Instance { get; private set; }
        
        public bool IsInFurnitureMode => _isInFurnitureMode;
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private bool _isInFurnitureMode;
        
        private PlayerInputActions.GameActions _gameInput;
        private PlayerInputActions.FurnitureActions _furnitureInput;
        
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
        }
        
        private void OnEnable()
        {
            _gameInput = InputManager.Instance.Game;
            _furnitureInput = InputManager.Instance.Furniture;

            _gameInput.EnterFurnitureMode.performed += OnEnterFurnitureMode;
            _furnitureInput.ExitFurnitureMode.performed += OnExitFurnitureMode;
            _furnitureInput.Place.performed += OnPlace;
            // _furnitureInput.CycleNext.performed += OnCycleNext;
            // _furnitureInput.CyclePrev.performed += OnCyclePrev;
            _furnitureInput.Rotate.performed += OnRotate;
            _furnitureInput.Mirror.performed += OnMirror;
        }

        private void OnDisable()
        {
            _gameInput.EnterFurnitureMode.performed -= OnEnterFurnitureMode;
            _furnitureInput.ExitFurnitureMode.performed -= OnExitFurnitureMode;
            _furnitureInput.Place.performed -= OnPlace;
            // _furnitureInput.CycleNext.performed -= OnCycleNext;
            // _furnitureInput.CyclePrev.performed -= OnCyclePrev;
            _furnitureInput.Rotate.performed -= OnRotate;
            _furnitureInput.Mirror.performed -= OnMirror;
        }

        private void Update()
        {
            // TODO: Implement
        }

        #region Input Callbacks

        private void OnEnterFurnitureMode(InputAction.CallbackContext ctx)
        {
            _isInFurnitureMode = true;
            
            InputManager.Instance.SwitchContext(InputContext.Furniture);
            
            FurnitureEditModeManager.Instance.EnterFurnitureMode();
        }
        
        private void OnExitFurnitureMode(InputAction.CallbackContext ctx)
        {
            _isInFurnitureMode = false;
            
            InputManager.Instance.SwitchContext(InputContext.Game);
            
            FurnitureEditModeManager.Instance.ExitFurnitureMode();
        }

        private void OnPlace(InputAction.CallbackContext ctx)
        {
            FurnitureEditModeManager.Instance.TryPlaceFurniture();
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            
        }

        private void OnMirror(InputAction.CallbackContext ctx)
        {
            
        }

        #endregion

        public void Enable()
        {
            throw new System.NotImplementedException();
        }

        public void Disable()
        {
            throw new System.NotImplementedException();
        }
    }
}