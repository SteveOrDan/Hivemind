using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Building;

namespace Input
{
    public enum InputContext
    {
        Game,
        Chat,
        MainMenu,
        CellEditMode,
        FurnitureEditMode,
        WorkbenchEditMode
    }

    public class InputManager : MonoBehaviour
    {
        private static InputManager _instance;
        public static InputManager Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindFirstObjectByType<InputManager>();
                return _instance;
            }
        }

        private PlayerInputActions _actions;
        private Bee pendingWorkbenchSelectionBee;
        private bool awaitingWorkbenchSelection;

        public PlayerInputActions.GameActions Game => _actions.Game;
        public PlayerInputActions.ChatActions Chat => _actions.Chat;
        public PlayerInputActions.MainMenuActions MainMenu => _actions.MainMenu;
        public PlayerInputActions.EditModeActions EditMode => _actions.EditMode;
        public PlayerInputActions.CellEditModeActions CellEditMode => _actions.CellEditMode;
        public PlayerInputActions.FurnitureEditModeActions FurnitureEditMode => _actions.FurnitureEditMode;
        public PlayerInputActions.WorkbenchEditModeActions WorkbenchEditMode => _actions.WorkbenchEditMode;
        public PlayerInputActions.CameraActions Camera => _actions.Camera;

        private InputContext _currentContext;
        public InputContext CurrentContext => _currentContext;

        [SerializeField] private InputContext initialContext;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            _actions = new PlayerInputActions();
            SwitchContext(initialContext);
        }

        // Attiva la modalita in cui il click successivo su una workbench mette in coda
        // l'azione di lavoro per l'ape indicata.
        public void BeginWorkbenchSelection(Bee bee)
        {
            if (bee == null)
                return;

            pendingWorkbenchSelectionBee = bee;
            awaitingWorkbenchSelection = true;
        }

        private void CancelWorkbenchSelection()
        {
            pendingWorkbenchSelectionBee = null;
            awaitingWorkbenchSelection = false;
        }

        private void Update()
        {
            if (_currentContext != InputContext.Game)
                return;

            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            Vector2 screenPosition = _actions.Game.CursorPosition.ReadValue<Vector2>();
            Vector3 worldPosition3D = MouseInput.GetWorldPosition(screenPosition);
            Vector2 worldPosition = new Vector2(worldPosition3D.x, worldPosition3D.y);
            Collider2D hitCollider = Physics2D.OverlapPoint(worldPosition);

            if (awaitingWorkbenchSelection)
            {
                BeeWorkbench clickedWorkbench = hitCollider != null
                    ? hitCollider.GetComponentInParent<BeeWorkbench>()
                    : null;

                if (clickedWorkbench != null)
                {
                    if (pendingWorkbenchSelectionBee != null)
                        pendingWorkbenchSelectionBee.TryQueueWorkbenchAction(clickedWorkbench);

                    CancelWorkbenchSelection();
                    BeeClickHandler.CloseOpenMenu();
                    return;
                }

                CancelWorkbenchSelection();
            }

            ActionOption clickedAction = hitCollider != null
                ? hitCollider.GetComponentInParent<ActionOption>()
                : null;
            if (clickedAction != null)
            {
                clickedAction.BeeActionClick();
                BeeClickHandler.CloseOpenMenu();
                return;
            }

            BeeClickHandler.CloseOpenMenu();

            if (hitCollider == null)
            {
                BeeClickHandler.ClearSelection();
                QueenBeeClickHandler.ClearSelection();
                LarvaClickHandler.ClearSelection();
                return;
            }

            QueenBeeClickHandler clickedQueenBee = hitCollider.GetComponentInParent<QueenBeeClickHandler>();
            if (clickedQueenBee != null)
            {
                clickedQueenBee.OnClicked();
                return;
            }

            LarvaClickHandler clickedLarva = hitCollider.GetComponentInParent<LarvaClickHandler>();
            if (clickedLarva != null)
            {
                clickedLarva.OnClicked();
                return;
            }

            BeeClickHandler clickedBee = hitCollider.GetComponentInParent<BeeClickHandler>();
            if (clickedBee != null)
            {
                clickedBee.OnClicked();
                return;
            }

            BeeClickHandler.ClearSelection();
            QueenBeeClickHandler.ClearSelection();
            LarvaClickHandler.ClearSelection();
        }

        public void SwitchContext(InputContext newContext)
        {
            Game.Disable();
            Chat.Disable();
            MainMenu.Disable();
            EditMode.Disable();
            CellEditMode.Disable();
            FurnitureEditMode.Disable();
            WorkbenchEditMode.Disable();
            Camera.Disable();

            switch (newContext)
            {
                case InputContext.Game:
                    Game.Enable();
                    Camera.Enable();
                    break;

                case InputContext.Chat:
                    Chat.Enable();
                    break;

                case InputContext.MainMenu:
                    MainMenu.Enable();
                    break;

                case InputContext.CellEditMode:
                    EditMode.Enable();
                    CellEditMode.Enable();
                    Camera.Enable();
                    break;

                case InputContext.FurnitureEditMode:
                    EditMode.Enable();
                    FurnitureEditMode.Enable();
                    Camera.Enable();
                    break;

                case InputContext.WorkbenchEditMode:
                    EditMode.Enable();
                    WorkbenchEditMode.Enable();
                    Camera.Enable();
                    break;

                default:
                    Debug.LogError($"[InputManager] Unhandled context {newContext}");
                    break;
            }

            _currentContext = newContext;
        }

        private void OnDestroy() => _actions?.Dispose();
    }
}



