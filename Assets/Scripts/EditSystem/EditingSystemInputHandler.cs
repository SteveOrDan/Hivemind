using EditSystem.CellEditMode;
using EditSystem.FurnitureEditMode;
using EditSystem.WorkbenchEditMode;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace EditSystem
{
    public enum EditMode
    {
        Cell,
        Furniture,
        Workbench
    }
    
    public class EditingSystemInputHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private SimpleEditModeUIController uiController;
        
        // --- Public API ----------------------------------------------------------------------------------------------

        public static EditingSystemInputHandler Instance { get; private set; }
        
        // Main check if false all other modes are false
        public bool InEditMode { get; private set; }
        
        // Sub-modes available only when InEditMode is true
        public bool InCellEditMode { get; private set; }
        public bool InFurnitureEditMode { get; private set; }
        public bool InWorkBenchEditMode { get; private set; }
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private EditMode _lastOpenedEditMode =  EditMode.Cell;
        private IEditModeManager _activeEditModeManager;
        
        private PlayerInputActions.GameActions _gameActions;
        private PlayerInputActions.EditModeActions _editModeActions;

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
            _gameActions = InputManager.Instance.Game;
            _editModeActions = InputManager.Instance.EditMode;

            _gameActions.EnterEditMode.performed += OnEnterEditMode;
            _editModeActions.ExitEditMode.performed += OnExitEditMode;
        }
        
        private void OnDisable()
        {
            _gameActions.EnterEditMode.performed -= OnEnterEditMode;
            _editModeActions.ExitEditMode.performed -= OnExitEditMode;
        }

        #region Input Actions Callbacks

        private void OnEnterEditMode(InputAction.CallbackContext ctx)
        {
            EnterEditMode();
        }

        private void OnExitEditMode(InputAction.CallbackContext ctx)
        {
            ExitEditMode();
        }

        #endregion
        
        public void EnterEditMode()
        {
            InEditMode = true;
            
            NotifyAllManagersEditModeEntered();
            ActivateMode(_lastOpenedEditMode);
            uiController.OnEnterEditMode(_lastOpenedEditMode);
        }

        // public void EnterSpecificEditMode(EditMode mode)
        // {
        //     InEditMode = true;
        //     
        //     NotifyAllManagersEditModeEntered();
        //     ActivateMode(mode);
        //     uiController.OnEnterSpecificEditMode(mode);
        // }

        public void ExitEditMode()
        {
            InEditMode = false;
            
            NotifyAllManagersEditModeExited();
            DisableAllModes();
            uiController.OnExitEditMode();
        }

        public void SwitchToEditMode(EditMode mode)
        {
            if (!InEditMode || mode == _lastOpenedEditMode)
            {
                return;
            }
            
            ActivateMode(mode);
            uiController.OnSwitchMode(mode);
        }

        private void ActivateMode(EditMode mode)
        {
            DisableAllModes();
            _lastOpenedEditMode = mode;
            
            _activeEditModeManager?.OnModeDeactivated();
            
            switch (mode)
            {
                case EditMode.Cell: 
                    InCellEditMode = true;
                    _activeEditModeManager = CellEditModeManager.Instance;
                    break;
                    
                case EditMode.Furniture: 
                    InFurnitureEditMode = true;
                    _activeEditModeManager = FurnitureEditModeManager.Instance;
                    break;
                
                case EditMode.Workbench: 
                    InWorkBenchEditMode = true;
                    _activeEditModeManager = WorkbenchEditModeManager.Instance;
                    break;
                
                default: 
                    _activeEditModeManager = null;
                    Debug.LogWarning($"Unexpected EditMode: {mode}");
                    break;
            }
            
            _activeEditModeManager?.OnModeActivated();
        }

        private void NotifyAllManagersEditModeEntered()
        {
            CellEditModeManager.Instance.OnEditModeEntered();
            FurnitureEditModeManager.Instance.OnEditModeEntered();
            WorkbenchEditModeManager.Instance.OnEditModeEntered();
        }

        private void NotifyAllManagersEditModeExited()
        {
            CellEditModeManager.Instance.OnEditModeExited();
            FurnitureEditModeManager.Instance.OnEditModeExited();
            WorkbenchEditModeManager.Instance.OnEditModeExited();
        }

        private void DisableAllModes()
        {
            InCellEditMode = false;
            InFurnitureEditMode = false;
            InWorkBenchEditMode = false;
        }
    }
}