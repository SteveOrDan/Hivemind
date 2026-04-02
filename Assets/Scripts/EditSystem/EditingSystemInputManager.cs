using EditSystem.CellEditMode;
using EditSystem.FurnitureEditMode;
using UnityEngine;

namespace EditSystem
{
    public enum EditMode
    {
        Cell,
        Furniture,
        WorkBench
    }
    
    public class EditingSystemInputManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private EditModeUIController uiController;
        
        // --- Public API ----------------------------------------------------------------------------------------------

        public static EditingSystemInputManager Instance { get; private set; }
        
        // Main check if false all other modes are false
        public bool InEditMode { get; private set; }
        
        // Sub-modes available only when InEditMode is true
        public bool InCellEditMode { get; private set; }
        public bool InFurnitureEditMode { get; private set; }
        public bool InWorkBenchEditMode { get; private set; }
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private EditMode _lastOpenedEditMode =  EditMode.Cell;
        private IEditModeInputHandler _activeInputHandler;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
        }

        public void EnterEditMode()
        {
            InEditMode = true;
            ActivateMode(_lastOpenedEditMode);
            uiController.OnEnterEditMode(_lastOpenedEditMode);
        }

        public void EnterSpecificEditMode(EditMode mode)
        {
            InEditMode = true;
            ActivateMode(mode);
            uiController.OnEnterSpecificEditMode(mode);
        }

        public void ExitEditMode()
        {
            InEditMode = false;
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
            
            _activeInputHandler?.Disable();
            
            switch (mode)
            {
                case EditMode.Cell: 
                    InCellEditMode = true;
                    _activeInputHandler = CellEditModeInputHandler.Instance;
                    break;
                    
                case EditMode.Furniture: 
                    InFurnitureEditMode = true;
                    _activeInputHandler = FurnitureEditModeInputHandler.Instance;
                    break;
                
                case EditMode.WorkBench: 
                    InWorkBenchEditMode = true;
                    _activeInputHandler = null; // TODO: Add when available
                    break;
                
                default: 
                    _activeInputHandler = null;
                    Debug.LogWarning($"Unexpected EditMode: {mode}");
                    break;
            }
            
            _activeInputHandler?.Enable();
        }

        private void DisableAllModes()
        {
            InCellEditMode = false;
            InFurnitureEditMode = false;
            InWorkBenchEditMode = false;
        }
    }
}