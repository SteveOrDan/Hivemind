using Input;
using MouseInputs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchEditModeInputHandler : MonoBehaviour
    {
        // --- References ----------------------------------------------------------------------------------------------

        [Header("References")] [SerializeField]
        private Grid subGrid;

        // --- Private variables ---------------------------------------------------------------------------------------

        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell = Vector3Int.one; // Use Vector3Int.one as null value

        private PlayerInputActions.WorkbenchEditModeActions _workbenchEditModeActions;

        // --- Public API ----------------------------------------------------------------------------------------------

        public static WorkbenchEditModeInputHandler Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void Update()
        {
            if (EditingSystemInputHandler.Instance == null) return;
            if (!EditingSystemInputHandler.Instance.InWorkBenchEditMode ||
                !EditingSystemInputHandler.Instance.InEditMode) return;

            var screenPos = _workbenchEditModeActions.CursorPosition.ReadValue<Vector2>();
            _hoveredCell = MouseInput.GetCell(subGrid, screenPos);

            if (_hoveredCell != _lastHoveredCell)
            {
                _lastHoveredCell = _hoveredCell;
                WorkbenchEditModeManager.Instance.UpdatePreview(_hoveredCell);
            }
        }

        private void OnEnable()
        {
            _workbenchEditModeActions = InputManager.Instance.WorkbenchEditMode;

            _workbenchEditModeActions.Place.performed += OnPlace;
            _workbenchEditModeActions.Rotate.performed += OnRotate;
            _workbenchEditModeActions.Mirror.performed += OnMirror;
            _workbenchEditModeActions.Cancel.performed += OnCancel;
        }

        private void OnDisable()
        {
            _workbenchEditModeActions.Place.performed -= OnPlace;
            _workbenchEditModeActions.Rotate.performed -= OnRotate;
            _workbenchEditModeActions.Mirror.performed -= OnMirror;
            _workbenchEditModeActions.Cancel.performed -= OnCancel;
        }

        #region Input Callbacks

        private void OnPlace(InputAction.CallbackContext ctx)
        {
            if (InputManager.Instance.PointerOverUI) return;

            WorkbenchEditModeManager.Instance.TryPlace(_hoveredCell);
        }

        private void OnCancel(InputAction.CallbackContext ctx)
        {
            WorkbenchEditModeManager.Instance.ClearPreview();
        }

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            WorkbenchEditModeManager.Instance.OnRotate(_hoveredCell);
        }

        private void OnMirror(InputAction.CallbackContext ctx)
        {
            WorkbenchEditModeManager.Instance.OnMirror(_hoveredCell);
        }

        #endregion
    }
}