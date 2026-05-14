using System.Collections.Generic;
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
            _cellEditModeActions.ScrollBuildTarget.performed += OnScrollBuildTarget;
        }

        private void OnDisable()
        {
            _cellEditModeActions.Paint.started -= OnPaintStarted;
            _cellEditModeActions.Paint.canceled -= OnPaintCanceled;
            _cellEditModeActions.Delete.started -= OnDeleteStarted;
            _cellEditModeActions.Delete.canceled -= OnDeleteCanceled;
            _cellEditModeActions.Confirm.performed -= OnConfirm;
            _cellEditModeActions.Cancel.performed -= OnCancel;
            _cellEditModeActions.ScrollBuildTarget.performed -= OnScrollBuildTarget;
        }

        #region Input Manager Callbacks

        private void OnPaintStarted(InputAction.CallbackContext ctx)
        {
            _isPainting = true;
        }

        private void OnPaintCanceled(InputAction.CallbackContext ctx)
        {
            _isPainting = false;
            _lastHoveredCell = Vector3Int.one;
        }

        private void OnDeleteStarted(InputAction.CallbackContext ctx)
        {
            _isDeleting = true;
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

        private void OnScrollBuildTarget(InputAction.CallbackContext ctx)
        {
            if (!CellEditModeManager.Instance.CanChangeTarget) return;

            var scroll = ctx.ReadValue<Vector2>().y;
            if (scroll == 0f) return;

            var playerIds = new List<ulong>(HiveRegistry.GetAllPlayerIds());
            if (playerIds.Count <= 1) return;

            var currentIdx = playerIds.IndexOf(CellEditModeManager.Instance.currentTargetId);
            if (currentIdx < 0) currentIdx = 0;

            var dir = scroll > 0f ? 1 : -1;
            var newIdx = (currentIdx + dir + playerIds.Count) % playerIds.Count;
            var newTarget = playerIds[newIdx];

            if (newTarget == CellEditModeManager.Instance.currentTargetId) return;

            CellEditModeManager.Instance.currentTargetId = newTarget;
            CellEditModeManager.Instance.ShowPaintableCells();

            CellEditModeManager.Instance.UpdateTargetId(newTarget);
        }

        #endregion
    }
}