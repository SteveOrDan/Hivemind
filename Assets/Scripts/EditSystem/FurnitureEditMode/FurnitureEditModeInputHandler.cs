using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeInputHandler : MonoBehaviour
    {
        // --- Public API ----------------------------------------------------------------------------------------------
        
        public static FurnitureEditModeInputHandler Instance { get; private set; }
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private PlayerInputActions.FurnitureEditModeActions _furnitureEditModeActions;
        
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
            _furnitureEditModeActions = InputManager.Instance.FurnitureEditMode;

            _furnitureEditModeActions.Place.performed += OnPlace;
            _furnitureEditModeActions.Rotate.performed += OnRotate;
            _furnitureEditModeActions.Mirror.performed += OnMirror;
        }

        private void OnDisable()
        {
            _furnitureEditModeActions.Place.performed -= OnPlace;
            _furnitureEditModeActions.Rotate.performed -= OnRotate;
            _furnitureEditModeActions.Mirror.performed -= OnMirror;
        }

        private void Update()
        {
            // TODO: Implement - Handle mouse movement (hovering on cells)
            if (EditingSystemInputHandler.Instance == null) return;
            if (!EditingSystemInputHandler.Instance.InFurnitureEditMode || 
                !EditingSystemInputHandler.Instance.InEditMode) return;
            
        }

        #region Input Callbacks

        private void OnPlace(InputAction.CallbackContext ctx)
        {
            // FurnitureEditModeManager.Instance.TryPlaceFurniture();
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            // FurnitureEditModeManager.Instance.TryRotateFurniture();
        }

        private void OnMirror(InputAction.CallbackContext ctx)
        {
            // FurnitureEditModeManager.Instance.TryMirrorFurniture();
        }

        #endregion
    }
}