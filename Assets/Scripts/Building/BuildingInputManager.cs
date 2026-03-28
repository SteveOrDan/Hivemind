using System.Collections.Generic;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Building
{
    public class BuildingInputManager : MonoBehaviour
    {
        public static BuildingInputManager Instance { get; private set; }
        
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
        
            _gameInput.ToggleBuildMode.performed += OnToggleBuildMode;
            _buildInput.ToggleBuildMode.performed += OnToggleBuildMode;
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
            _gameInput.ToggleBuildMode.performed -= OnToggleBuildMode;
            _buildInput.ToggleBuildMode.performed -= OnToggleBuildMode;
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
                BuildingSystemManager.Instance.HandlePaintInput(_hoveredCell);
            }
            if (_isDeleting)
            {
                _lastHoveredCell = _hoveredCell;
                BuildingSystemManager.Instance.HandleDeleteInput(_hoveredCell);
            }
        }

        #region Input Manager Callbacks

        private void OnToggleBuildMode(InputAction.CallbackContext ctx)
        {
            _buildMode = !_buildMode;
            Debug.Log($"[BuildingSystem] Build mode: {(_buildMode ? "ON" : "OFF")}");

            if (_buildMode)
            {
                // Sync with all other players' build interface
                BuildingSystemManager.Instance.EnterBuildMode();
                
                InputManager.Instance.SwitchContext(InputContext.Building);
            }
            else
            {
                // Hide all players' build interface (rollback uncommitted changes?)
                BuildingSystemManager.Instance.ExitBuildMode();
                
                InputManager.Instance.SwitchContext(InputContext.Game);
            }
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

        private void OnConfirm(InputAction.CallbackContext ctx) => BuildingSystemManager.Instance.ConfirmPlacement();
        private void OnCancel(InputAction.CallbackContext ctx)  => BuildingSystemManager.Instance.CancelPlacement();
        
        private void OnScrollBuildTarget(InputAction.CallbackContext ctx)
        {
            if (!BuildingSystemManager.Instance.CanChangeTarget) return;

            float scroll = ctx.ReadValue<Vector2>().y;
            if (scroll == 0f) return;

            var playerIds = new List<ulong>(HiveRegistry.GetAllPlayerIds());
            if (playerIds.Count <= 1) return;

            int currentIdx = playerIds.IndexOf(BuildingSystemManager.Instance.currentTargetId);
            if (currentIdx < 0) currentIdx = 0;

            int dir = scroll > 0f ? 1 : -1;
            int newIdx = (currentIdx + dir + playerIds.Count) % playerIds.Count;
            ulong newTarget = playerIds[newIdx];

            if (newTarget == BuildingSystemManager.Instance.currentTargetId) return;

            BuildingSystemManager.Instance.currentTargetId = newTarget;
            BuildingSystemManager.Instance.ShowPaintableCells();

            BuildingSystemManager.Instance.UpdateTargetId(newTarget);
        }

        #endregion
    }
}