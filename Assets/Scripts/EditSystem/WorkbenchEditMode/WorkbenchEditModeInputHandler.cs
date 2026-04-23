using Building;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchEditModeInputHandler : MonoBehaviour
    {
        // --- References ----------------------------------------------------------------------------------------------
        
        [Header("References")]
        [SerializeField] private Grid subGrid;
        
        // --- Public API ----------------------------------------------------------------------------------------------
        
        public static WorkbenchEditModeInputHandler Instance { get; private set; }
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell = Vector3Int.one; // Use Vector3Int.one as null value
        
        private PlayerInputActions.WorkbenchEditModeActions _workbenchEditModeActions;
        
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
            _workbenchEditModeActions = InputManager.Instance.WorkbenchEditMode;

            _workbenchEditModeActions.Place.performed += OnPlace;
            _workbenchEditModeActions.Rotate.performed += OnRotate;
            _workbenchEditModeActions.Mirror.performed += OnMirror;
        }

        private void OnDisable()
        {
            _workbenchEditModeActions.Place.performed -= OnPlace;
            _workbenchEditModeActions.Rotate.performed -= OnRotate;
            _workbenchEditModeActions.Mirror.performed -= OnMirror;
        }

        private void Update()
        {
            if (EditingSystemInputHandler.Instance == null) return;
            if (!EditingSystemInputHandler.Instance.InWorkBenchEditMode || 
                !EditingSystemInputHandler.Instance.InEditMode) return;

            Vector2 screenPos = _workbenchEditModeActions.CursorPosition.ReadValue<Vector2>();
            _hoveredCell = MouseInput.GetCell(subGrid, screenPos);

            if (_hoveredCell != _lastHoveredCell)
            {
                _lastHoveredCell = _hoveredCell;
                // WorkbenchEditModeManager.Instance.UpdatePreview(_hoveredCell);
            }
        }

        #region Input Callbacks

        private void OnPlace(InputAction.CallbackContext ctx)
        {
            // WorkbenchEditModeManager.Instance.TryPlace(_hoveredCell);
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            // WorkbenchEditModeManager.Instance.OnRotate(_hoveredCell);
        }

        private void OnMirror(InputAction.CallbackContext ctx)
        {
            // WorkbenchEditModeManager.Instance.OnMirror(_hoveredCell);
        }

        #endregion
    }
}