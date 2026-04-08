using System.Collections.Generic;
using Building;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.CellEditMode
{
    public class CellEditModeInputHandler : MonoBehaviour
    {
        public static CellEditModeInputHandler Instance { get; private set; }
        
        public Vector3Int HoveredCell => _hoveredCell;
        
        // --- References ----------------------------------------------------------------------------------------------
        
        [Header("References")]
        [SerializeField] private Grid grid;

        // --- Runtime state -------------------------------------------------------------------------------------------

        private bool _isPainting;
        private bool _isDeleting;
        private bool _hasPainted;
        
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell = Vector3Int.one; // Use Vector3Int.one as null value

        private PlayerInputActions.CellEditModeActions _cellEditModeActions;
        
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
        
        private void Update()
        {
            if (EditingSystemInputHandler.Instance == null) return;
            if (!EditingSystemInputHandler.Instance.InCellEditMode || 
                !EditingSystemInputHandler.Instance.InEditMode) return;
            
            Vector2 screenPos = _cellEditModeActions.CursorPosition.ReadValue<Vector2>();
            _hoveredCell = MouseInput.GetCell(grid, screenPos);
            
            if (_hoveredCell == _lastHoveredCell) 
                return;

            if (_isPainting)
            {
                _lastHoveredCell = _hoveredCell;
                CellEditModeManager.Instance.HandlePaintInput(_hoveredCell);
            }
            if (_isDeleting)
            {
                _lastHoveredCell = _hoveredCell;
                CellEditModeManager.Instance.HandleDeleteInput(_hoveredCell);
            }
        }

        #region Input Manager Callbacks
        
        private void OnPaintStarted(InputAction.CallbackContext ctx)  => _isPainting = true;
        private void OnPaintCanceled(InputAction.CallbackContext ctx)
        {
            _isPainting = false;
            _lastHoveredCell = Vector3Int.one;
        }

        private void OnDeleteStarted(InputAction.CallbackContext ctx)  => _isDeleting = true;
        private void OnDeleteCanceled(InputAction.CallbackContext ctx)
        {
            _isDeleting = false;
            _lastHoveredCell = Vector3Int.one;
        }

        private void OnConfirm(InputAction.CallbackContext ctx) => CellEditModeManager.Instance.ConfirmPlacement();
        private void OnCancel(InputAction.CallbackContext ctx)  => CellEditModeManager.Instance.CancelPlacement();
        
        private void OnScrollBuildTarget(InputAction.CallbackContext ctx)
        {
            if (!CellEditModeManager.Instance.CanChangeTarget) return;

            float scroll = ctx.ReadValue<Vector2>().y;
            if (scroll == 0f) return;

            var playerIds = new List<ulong>(HiveRegistry.GetAllPlayerIds());
            if (playerIds.Count <= 1) return;

            int currentIdx = playerIds.IndexOf(CellEditModeManager.Instance.currentTargetId);
            if (currentIdx < 0) currentIdx = 0;

            int dir = scroll > 0f ? 1 : -1;
            int newIdx = (currentIdx + dir + playerIds.Count) % playerIds.Count;
            ulong newTarget = playerIds[newIdx];

            if (newTarget == CellEditModeManager.Instance.currentTargetId) return;

            CellEditModeManager.Instance.currentTargetId = newTarget;
            CellEditModeManager.Instance.ShowPaintableCells();

            CellEditModeManager.Instance.UpdateTargetId(newTarget);
        }

        #endregion
    }
}