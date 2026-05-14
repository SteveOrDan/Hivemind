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
        [Header("References")] [SerializeField]
        private SimpleEditModeUIController uiController;

        private IEditModeManager _activeEditModeManager;
        private PlayerInputActions.EditModeActions _editModeActions;

        private PlayerInputActions.GameActions _gameActions;

        private EditMode _lastOpenedEditMode = EditMode.Cell;

        public static EditingSystemInputHandler Instance { get; private set; }

        public bool InEditMode { get; private set; }
        public bool InCellEditMode { get; private set; }
        public bool InFurnitureEditMode { get; private set; }
        public bool InWorkBenchEditMode { get; private set; }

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

            _gameActions.EnterEditMode.performed += OnEnterEditModeInput;
            _editModeActions.ExitEditMode.performed += OnExitEditModeInput;
        }

        private void OnDisable()
        {
            _gameActions.EnterEditMode.performed -= OnEnterEditModeInput;
            _editModeActions.ExitEditMode.performed -= OnExitEditModeInput;
        }

        private void OnEnterEditModeInput(InputAction.CallbackContext ctx)
        {
            EnterEditMode();
        }

        private void OnExitEditModeInput(InputAction.CallbackContext ctx)
        {
            ExitEditMode();
        }

        // --- Public API ---

        public void EnterEditMode()
        {
            EnterEditMode(_lastOpenedEditMode);
        }

        public void EnterEditMode(EditMode mode)
        {
            if (InEditMode) return;
            InEditMode = true;

            NotifyAllManagersEditModeEntered();
            ActivateMode(mode);
            uiController.OnEnterEditMode(mode);
        }

        public void ExitEditMode()
        {
            if (!InEditMode) return;
            InEditMode = false;

            _activeEditModeManager?.OnModeDeactivated();
            _activeEditModeManager = null;
            NotifyAllManagersEditModeExited();
            DisableAllModes();
            uiController.OnExitEditMode();
            InputManager.Instance.SwitchContext(InputContext.Game);
        }

        public void ToggleEditMode()
        {
            if (InEditMode) ExitEditMode();
            else EnterEditMode();
        }

        public void ActivateMode(EditMode mode)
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

        // --- Helpers ---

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