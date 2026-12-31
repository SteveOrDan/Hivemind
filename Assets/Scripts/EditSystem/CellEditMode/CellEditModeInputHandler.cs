using Input;
using MouseInputs;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.CellEditMode
{
    public class CellEditModeInputHandler : MonoBehaviour
    {
        // --- References ----------------------------------------------------------------------------------------------

        [Header("References")] [SerializeField]
        private Grid grid;

        private PlayerInputActions.CellEditModeActions _cellEditModeActions;
        private bool _hasPainted;

        private bool _isDeleting;

        // --- Runtime state -------------------------------------------------------------------------------------------

        private bool _isPainting;
        private Vector3Int _lastHoveredCell = Vector3Int.one; // Use Vector3Int.one as null value
        public static CellEditModeInputHandler Instance { get; private set; }

        public Vector3Int HoveredCell { get; private set; }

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
            if (!EditingSystemInputHandler.Instance.InCellEditMode ||
                !EditingSystemInputHandler.Instance.InEditMode) return;

            var screenPos = _cellEditModeActions.CursorPosition.ReadValue<Vector2>();
            HoveredCell = MouseInput.GetCell(grid, screenPos);

            if (HoveredCell == _lastHoveredCell)
                return;

            if (_isPainting)
            {
                _lastHoveredCell = HoveredCell;
                CellEditModeManager.Instance.HandlePaintInput(HoveredCell);
            }

            if (_isDeleting)
            {
                _lastHoveredCell = HoveredCell;
                CellEditModeManager.Instance.HandleDeleteInput(HoveredCell);
            }
        }

        private void OnEnable()
        {
            _cellEditModeActions = InputManager.Instance.CellEditMode;

            _cellEditModeActions.Paint.started += OnPaintStarted;
            _cellEditModeActions.Paint.canceled += OnPaintCanceled;
            _cellEditModeActions.Delete.started += OnDeleteStarted;
            _cellEditModeActions.Delete.canceled += OnDeleteCanceled;
            _cellEditModeActions.Confirm.performed += OnConfirm;
            _cellEditModeActions.Cancel.performed += OnCancel;
            _cellEditModeActions.SelectBuildTarget.performed += OnSelectBuildTarget;
        }

        private void OnDisable()
        {
            _cellEditModeActions.Paint.started -= OnPaintStarted;
            _cellEditModeActions.Paint.canceled -= OnPaintCanceled;
            _cellEditModeActions.Delete.started -= OnDeleteStarted;
            _cellEditModeActions.Delete.canceled -= OnDeleteCanceled;
            _cellEditModeActions.Confirm.performed -= OnConfirm;
            _cellEditModeActions.Cancel.performed -= OnCancel;
            _cellEditModeActions.SelectBuildTarget.performed -= OnSelectBuildTarget;
        }

        #region Input Manager Callbacks

        private void OnPaintStarted(InputAction.CallbackContext ctx)
        {
            _isPainting = !InputManager.Instance.PointerOverUI;
        }

        private void OnPaintCanceled(InputAction.CallbackContext ctx)
        {
            _isPainting = false;
            _lastHoveredCell = Vector3Int.one;
        }

        private void OnDeleteStarted(InputAction.CallbackContext ctx)
        {
            _isDeleting = !InputManager.Instance.PointerOverUI;
        }

        private void OnDeleteCanceled(InputAction.CallbackContext ctx)
        {
            _isDeleting = false;
            _lastHoveredCell = Vector3Int.one;
        }

        private void OnConfirm(InputAction.CallbackContext ctx)
        {
            CellEditModeManager.Instance.ConfirmPlacement();
        }

        private void OnCancel(InputAction.CallbackContext ctx)
        {
            CellEditModeManager.Instance.CancelPlacement();
        }

        private void OnSelectBuildTarget(InputAction.CallbackContext ctx)
        {
            if (!CellEditModeManager.Instance.CanChangeTarget) return;

            // Key 1 selects player P1, key 2 selects P2, and so on
            var playerTag = (PlayerNumTag)(int.Parse(ctx.control.name) - 1);

            foreach (var (playerId, entry) in HiveRegistry.GetRegistry())
            {
                if (entry.PlayerNumTag != playerTag) continue;
                if (playerId == CellEditModeManager.Instance.currentTargetId) return;

                CellEditModeManager.Instance.currentTargetId = playerId;
                CellEditModeManager.Instance.ShowPaintableCells();

                CellEditModeManager.Instance.UpdateTargetId(playerId);
                return;
            }
        }

        #endregion
    }
}