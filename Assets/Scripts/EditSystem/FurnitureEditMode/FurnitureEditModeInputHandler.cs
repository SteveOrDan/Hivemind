using Building;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeInputHandler : MonoBehaviour
    {
        // --- References ----------------------------------------------------------------------------------------------
        
        [Header("References")]
        [SerializeField] private Grid subGrid;
        
        // --- Public API ----------------------------------------------------------------------------------------------
        
        public static FurnitureEditModeInputHandler Instance { get; private set; }
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell = Vector3Int.one; // Use Vector3Int.one as null value
        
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
            if (EditingSystemInputHandler.Instance == null) return;
            if (!EditingSystemInputHandler.Instance.InFurnitureEditMode || 
                !EditingSystemInputHandler.Instance.InEditMode) return;

            Vector2 screenPos = _furnitureEditModeActions.CursorPosition.ReadValue<Vector2>();
            _hoveredCell = MouseInput.GetCell(subGrid, screenPos);

            if (_hoveredCell != _lastHoveredCell)
            {
                _lastHoveredCell = _hoveredCell;
                FurnitureEditModeManager.Instance.UpdatePreview(_hoveredCell);
            }
        }

        #region Input Callbacks

        private void OnPlace(InputAction.CallbackContext ctx)
        {
            FurnitureEditModeManager.Instance.TryPlace(_hoveredCell);
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            FurnitureEditModeManager.Instance.OnRotate(_hoveredCell);
        }

        private void OnMirror(InputAction.CallbackContext ctx)
        {
            FurnitureEditModeManager.Instance.OnMirror(_hoveredCell);
        }

        #endregion
    }
}