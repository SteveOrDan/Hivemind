using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Building;
using EditSystem.WorkbenchEditMode;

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
            Debug.Log("[Lavoro] Seleziona una workbench per assegnare un'ape al lavoro.");
        }

        private void CancelWorkbenchSelection()
        {
            pendingWorkbenchSelectionBee = null;
            awaitingWorkbenchSelection = false;
        }

        private void Update()
        {
            if (awaitingWorkbenchSelection &&
                Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Debug.Log("[Lavoro][Input] ESC premuto durante la selezione della workbench.");
                CancelWorkbenchSelection();
                BeeClickHandler.CloseOpenMenu();
                Debug.Log("[Lavoro] Selezione della workbench annullata.");
                return;
            }

            if (_currentContext != InputContext.Game)
                return;

            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;

            Vector2 screenPosition = _actions.Game.CursorPosition.ReadValue<Vector2>();
            Vector3 worldPosition3D = MouseInput.GetWorldPosition(screenPosition);
            Vector2 worldPosition = new Vector2(worldPosition3D.x, worldPosition3D.y);
            Physics2D.SyncTransforms();
            Collider2D[] hitColliders = Physics2D.OverlapPointAll(worldPosition);
            Collider2D hitCollider = hitColliders.Length > 0 ? hitColliders[0] : null;

            Debug.Log($"[Lavoro][Input] Click ricevuto. Menu aperto: {BeeClickHandler.CurrentOpenMenu != null}, In attesa bench: {awaitingWorkbenchSelection}, Hit: {hitColliders.Length}.");
            LogHitColliders(hitColliders);

            if (BeeClickHandler.CurrentOpenMenu != null)
            {
                Debug.Log("[Lavoro][Input] Controllo click sulle opzioni del menu ape.");
                BeeActionClickHandler menuActionHandler = FindComponentInHitsUnderRoot<BeeActionClickHandler>(
                    hitColliders,
                    BeeClickHandler.CurrentOpenMenu.transform);
                if (menuActionHandler != null)
                {
                    Debug.Log("[Lavoro][Input] Trovato BeeActionClickHandler sotto il menu aperto.");
                    menuActionHandler.OnClicked();
                    BeeClickHandler.CloseOpenMenu();
                    BeeClickHandler.ClearSelection();
                    return;
                }

                ActionOption menuAction = FindComponentInHitsUnderRoot<ActionOption>(
                    hitColliders,
                    BeeClickHandler.CurrentOpenMenu.transform);
                if (menuAction != null)
                {
                    Debug.Log("[Lavoro][Input] Trovata ActionOption sotto il menu aperto.");
                    menuAction.BeeActionClick();
                    BeeClickHandler.CloseOpenMenu();
                    BeeClickHandler.ClearSelection();
                    return;
                }

                Debug.Log("[Lavoro][Input] Nessuna opzione del menu rilevata su questo click.");
            }

            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                Debug.Log("[Lavoro][Input] Click bloccato da EventSystem.IsPointerOverGameObject().");
                return;
            }

            if (awaitingWorkbenchSelection)
            {
                Debug.Log("[Lavoro][Input] Modalita selezione workbench attiva, controllo la bench cliccata.");
                Workbench clickedWorkbench = FindComponentInHits<Workbench>(hitColliders);

                if (clickedWorkbench != null)
                {
                    Debug.Log("[Lavoro][Input] Hai cliccato una workbench.");

                    if (!clickedWorkbench.HasFreeSlots())
                    {
                        Debug.Log("LA BENCH NON HA POSTI LIBERI, ASPETTA O SCEGLI ALTRA BENCH.");
                    }
                    else if (pendingWorkbenchSelectionBee != null)
                    {
                        Debug.Log("[Lavoro][Input] La workbench ha posti liberi. Provo a mettere in coda il lavoro per l'ape selezionata.");
                        pendingWorkbenchSelectionBee.TryQueueWorkbenchAction(clickedWorkbench);
                    }
                    else
                    {
                        Debug.LogWarning("[Lavoro][Input] Nessuna ape selezionata mentre ero in attesa della workbench.");
                    }

                    CancelWorkbenchSelection();
                    BeeClickHandler.CloseOpenMenu();
                    return;
                }

                Debug.Log("[Lavoro][Input] Nessuna workbench trovata sul click corrente. Annullata la selezione workbench.");
                CancelWorkbenchSelection();
            }

            BeeActionClickHandler clickedActionHandler = FindComponentInHits<BeeActionClickHandler>(hitColliders);
            if (clickedActionHandler != null)
            {
                Debug.Log("[Lavoro][Input] Trovato BeeActionClickHandler fuori dal menu prioritario.");
                clickedActionHandler.OnClicked();
                BeeClickHandler.CloseOpenMenu();
                BeeClickHandler.ClearSelection();
                return;
            }

            ActionOption clickedAction = FindComponentInHits<ActionOption>(hitColliders);
            if (clickedAction != null)
            {
                Debug.Log("[Lavoro][Input] Trovata ActionOption fuori dal menu prioritario.");
                clickedAction.BeeActionClick();
                BeeClickHandler.CloseOpenMenu();
                BeeClickHandler.ClearSelection();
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

            QueenBeeClickHandler clickedQueenBee = FindComponentInHits<QueenBeeClickHandler>(hitColliders);
            if (clickedQueenBee != null)
            {
                clickedQueenBee.OnClicked();
                return;
            }

            LarvaClickHandler clickedLarva = FindComponentInHits<LarvaClickHandler>(hitColliders);
            if (clickedLarva != null)
            {
                clickedLarva.OnClicked();
                return;
            }

            BeeClickHandler clickedBee = FindComponentInHits<BeeClickHandler>(hitColliders);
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

        private static T FindComponentInHits<T>(Collider2D[] hitColliders) where T : Component
        {
            if (hitColliders == null)
                return null;

            for (int i = 0; i < hitColliders.Length; i++)
            {
                if (hitColliders[i] == null)
                    continue;

                T component = hitColliders[i].GetComponentInParent<T>();
                if (component != null)
                    return component;
            }

            return null;
        }

        private static T FindComponentInHitsUnderRoot<T>(Collider2D[] hitColliders, Transform root) where T : Component
        {
            if (hitColliders == null || root == null)
                return null;

            for (int i = 0; i < hitColliders.Length; i++)
            {
                if (hitColliders[i] == null)
                    continue;

                Transform hitTransform = hitColliders[i].transform;
                if (!hitTransform.IsChildOf(root))
                    continue;

                T component = hitColliders[i].GetComponentInParent<T>();
                if (component != null)
                    return component;
            }

            return null;
        }

        private void LogHitColliders(Collider2D[] hitColliders)
        {
            if (hitColliders == null || hitColliders.Length == 0)
            {
                Debug.Log("[Lavoro][Input] Nessun collider colpito.");
                return;
            }

            Transform menuRoot = BeeClickHandler.CurrentOpenMenu != null
                ? BeeClickHandler.CurrentOpenMenu.transform
                : null;

            for (int i = 0; i < hitColliders.Length; i++)
            {
                Collider2D collider = hitColliders[i];
                if (collider == null)
                    continue;

                bool isUnderMenu = menuRoot != null && collider.transform.IsChildOf(menuRoot);
                Debug.Log($"[Lavoro][Input] Hit[{i}] = {collider.name} | Parent: {(collider.transform.parent != null ? collider.transform.parent.name : "None")} | SottoMenu: {isUnderMenu}");
            }
        }

        private void OnDestroy() => _actions?.Dispose();
    }
}



