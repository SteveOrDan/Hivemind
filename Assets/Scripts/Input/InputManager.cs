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

        // Gestisce il click nel contesto Game facendo un raycast 2D sul punto del mouse.
        // Se il collider colpito appartiene a un'azione ape o a un'ape, inoltra il click alla logica corretta.
        private void Update()
        {
            // Il click sulle api e attivo solo durante il gameplay normale.
            if (_currentContext != InputContext.Game)
                return;

            // Procede solo al frame in cui il tasto sinistro del mouse viene premuto.
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;

            // Evita di cliccare elementi del mondo quando il puntatore e sopra la UI.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            // Legge la posizione del cursore dall'action map gia gestita dall'InputManager.
            Vector2 screenPosition = _actions.Game.CursorPosition.ReadValue<Vector2>();

            // Converte la posizione schermo in coordinate mondo sul piano z=0.
            Vector3 worldPosition3D = MouseInput.GetWorldPosition(screenPosition);
            Vector2 worldPosition = new Vector2(worldPosition3D.x, worldPosition3D.y);

            // Cerca un collider 2D esattamente sotto il mouse.
            Collider2D hitCollider = Physics2D.OverlapPoint(worldPosition);

            // Se il collider appartiene a un bottone azione dell'ape, quel click ha priorita
            // rispetto all'ape sottostante.
            ActionOption clickedAction = hitCollider != null
                ? hitCollider.GetComponentInParent<ActionOption>()
                : null;
            if (clickedAction != null)
            {
                clickedAction.BeeActionClick();
                BeeClickHandler.CloseOpenMenu();
                return;
            }

            // Qualunque click che non finisca su un esagono chiude il menu azioni aperto.
            BeeClickHandler.CloseOpenMenu();

            // Se il click non colpisce nulla, il focus sull'ape precedente viene rimosso.
            if (hitCollider == null)
            {
                BeeClickHandler.ClearSelection();
                QueenBeeClickHandler.ClearSelection();
                LarvaClickHandler.ClearSelection();
                return;
            }

            // Se il collider appartiene alla regina, richiama il suo handler dedicato.
            QueenBeeClickHandler clickedQueenBee = hitCollider.GetComponentInParent<QueenBeeClickHandler>();
            if (clickedQueenBee != null)
            {
                clickedQueenBee.OnClicked();
                return;
            }

            // Se il collider appartiene a una larva, richiama il suo handler dedicato.
            LarvaClickHandler clickedLarva = hitCollider.GetComponentInParent<LarvaClickHandler>();
            if (clickedLarva != null)
            {
                clickedLarva.OnClicked();
                return;
            }

            // Se il collider appartiene a un'ape, richiama il suo handler di click.
            BeeClickHandler clickedBee = hitCollider.GetComponentInParent<BeeClickHandler>();
            if (clickedBee != null)
            {
                clickedBee.OnClicked();
                return;
            }

            // Se il click ha colpito altro ma non un'ape, la selezione corrente viene annullata.
            BeeClickHandler.ClearSelection();
            QueenBeeClickHandler.ClearSelection();
            LarvaClickHandler.ClearSelection();
        }

        public void SwitchContext(InputContext newContext)
        {
            // Disable every map first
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

                // FIX: For every edit sub-mode, also enable the shared EditMode map.
                // This ensures the E → ExitEditMode binding is always live while
                // the player is inside any part of the building system.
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
