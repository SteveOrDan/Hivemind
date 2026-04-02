using System.Collections.Generic;
using Building;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem.CellEditMode
{
    public class CellEditModeInputHandler : MonoBehaviour, IEditModeInputHandler
    {
        public static CellEditModeInputHandler Instance { get; private set; }
        
        public bool IsBuildMode => _buildMode;
        
        // --- References ----------------------------------------------------------------------------------------------
        
        [Header("References")]
        [SerializeField] private Grid grid;

        // --- Runtime state -------------------------------------------------------------------------------------------

        private bool _buildMode;
        private bool _isPainting;
        private bool _isDeleting;
        private bool _hasPainted;
        
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell = Vector3Int.one; // Use Vector3Int.one as null value

        private PlayerInputActions.GameActions _gameInput;
        private PlayerInputActions.BuildingActions _buildInput;
        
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
            _buildInput = InputManager.Instance.Building;
        
            _gameInput.EnterBuildMode.performed += OnEnterBuildMode;
            _buildInput.ExitBuildMode.performed += OnExitBuildMode;
            _buildInput.Paint.started += OnPaintStarted;
            _buildInput.Paint.canceled += OnPaintCanceled;
            _buildInput.Delete.started += OnDeleteStarted;
            _buildInput.Delete.canceled += OnDeleteCanceled;
            _buildInput.Confirm.performed += OnConfirm;
            _buildInput.Cancel.performed += OnCancel;
            _buildInput.ScrollBuildTarget.performed += OnScrollBuildTarget;
        }
        
        private void OnDisable()
        {
            _gameInput.EnterBuildMode.performed -= OnEnterBuildMode;
            _buildInput.ExitBuildMode.performed -= OnExitBuildMode;
            _buildInput.Paint.started -= OnPaintStarted;
            _buildInput.Paint.canceled -= OnPaintCanceled;
            _buildInput.Delete.started -= OnDeleteStarted;
            _buildInput.Delete.canceled -= OnDeleteCanceled;
            _buildInput.Confirm.performed -= OnConfirm;
            _buildInput.Cancel.performed -= OnCancel;
            _buildInput.ScrollBuildTarget.performed -= OnScrollBuildTarget;
        }
        
        private void Update()
        {
            if (!_buildMode) return;
            
            Vector2 screenPos = _buildInput.CursorPosition.ReadValue<Vector2>();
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

        private void OnEnterBuildMode(InputAction.CallbackContext ctx)
        {
            _buildMode = true;
            
            // Sync with all other players' build interface
            CellEditModeManager.Instance.EnterBuildMode();
                
            InputManager.Instance.SwitchContext(InputContext.Building);
        }
        
        private void OnExitBuildMode(InputAction.CallbackContext ctx)
        {
            _buildMode = false;
            
            // Hide all players' build interface (rollback uncommitted changes?)
            CellEditModeManager.Instance.ExitBuildMode();
                
            InputManager.Instance.SwitchContext(InputContext.Game);
        }
        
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