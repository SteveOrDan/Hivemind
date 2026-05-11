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
        EditMode,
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
            // TODO: Keep updated with new input action maps
            
            _actions.Game.Disable();
            _actions.Chat.Disable();
            _actions.MainMenu.Disable();
            _actions.EditMode.Disable();
            _actions.CellEditMode.Disable();
            _actions.FurnitureEditMode.Disable();
            _actions.WorkbenchEditMode.Disable();

            switch (newContext)
            {
                case InputContext.Game:
                    _actions.Game.Enable();
                    break;

                case InputContext.Chat:
                    _actions.Chat.Enable();
                    break;

                case InputContext.MainMenu:
                    _actions.MainMenu.Enable();
                    break;
                
                case InputContext.EditMode:
                    _actions.EditMode.Enable();
                    break;

                case InputContext.CellEditMode:
                    _actions.CellEditMode.Enable();
                    break;

                case InputContext.FurnitureEditMode:
                    _actions.FurnitureEditMode.Enable();
                    break;
                
                case InputContext.WorkbenchEditMode:
                    _actions.WorkbenchEditMode.Enable();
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
