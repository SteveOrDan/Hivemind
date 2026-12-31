using Bee;
using EditSystem.WorkbenchEditMode;
using MouseInputs;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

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

        [SerializeField] private InputContext initialContext;

        private PlayerInputActions _actions;

        private bool _isTyping;

        private bool awaitingWorkbenchSelection;
        private Bee.Bee pendingWorkbenchSelectionBee;

        public static InputManager Instance
        {
            get
            {
                if (_instance == null)
                    _instance = FindFirstObjectByType<InputManager>();
                return _instance;
            }
        }

        public PlayerInputActions.GameActions Game => _actions.Game;
        public PlayerInputActions.ChatActions Chat => _actions.Chat;
        public PlayerInputActions.MainMenuActions MainMenu => _actions.MainMenu;
        public PlayerInputActions.EditModeActions EditMode => _actions.EditMode;
        public PlayerInputActions.CellEditModeActions CellEditMode => _actions.CellEditMode;
        public PlayerInputActions.FurnitureEditModeActions FurnitureEditMode => _actions.FurnitureEditMode;
        public PlayerInputActions.WorkbenchEditModeActions WorkbenchEditMode => _actions.WorkbenchEditMode;
        public PlayerInputActions.CameraActions Camera => _actions.Camera;
        public InputContext CurrentContext { get; private set; }

        public bool PointerOverUI { get; private set; }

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

        private void Update()
        {
            PointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            UpdateTyping();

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

            if (CurrentContext != InputContext.Game)
                return;

            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
                return;

            var screenPosition = _actions.Game.CursorPosition.ReadValue<Vector2>();
            var worldPosition3D = MouseInput.GetWorldPosition(screenPosition);
            var worldPosition = new Vector2(worldPosition3D.x, worldPosition3D.y);
            Physics2D.SyncTransforms();
            var hitColliders = Physics2D.OverlapPointAll(worldPosition);
            var hitCollider = hitColliders.Length > 0 ? hitColliders[0] : null;

            Debug.Log(
                $"[Lavoro][Input] Click ricevuto. Menu aperto: {BeeClickHandler.CurrentOpenMenu != null}, In attesa bench: {awaitingWorkbenchSelection}, Hit: {hitColliders.Length}.");
            LogHitColliders(hitColliders);

            if (BeeClickHandler.CurrentOpenMenu != null)
            {
                Debug.Log("[Lavoro][Input] Controllo click sulle opzioni del menu ape.");
                var menuActionHandler = FindComponentInHitsUnderRoot<BeeActionClickHandler>(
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

                var menuAction = FindComponentInHitsUnderRoot<ActionOption>(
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

            if (PointerOverUI)
            {
                Debug.Log("[Lavoro][Input] Click bloccato da EventSystem.IsPointerOverGameObject().");
                return;
            }

            if (awaitingWorkbenchSelection)
            {
                Debug.Log("[Lavoro][Input] Modalita selezione workbench attiva, controllo la bench cliccata.");
                var clickedWorkbench = FindComponentInHits<Workbench>(hitColliders);

                if (clickedWorkbench != null)
                {
                    Debug.Log("[Lavoro][Input] Hai cliccato una workbench.");

                    if (!clickedWorkbench.HasFreeSlots())
                    {
                        Debug.Log("LA BENCH NON HA POSTI LIBERI, ASPETTA O SCEGLI ALTRA BENCH.");
                    }
                    else if (pendingWorkbenchSelectionBee != null)
                    {
                        Debug.Log(
                            "[Lavoro][Input] La workbench ha posti liberi. Provo a mettere in coda il lavoro per l'ape selezionata.");
                        // Network-aware: on a non-host client this routes through
                        // a ServerRpc on the Bee; on the host it executes immediately.
                        // Same call works in single-player too because the bee
                        // detects !IsSpawned and falls back to the local path.
                        pendingWorkbenchSelectionBee.RequestQueueWorkbenchAt(clickedWorkbench.transform.position);
                    }
                    else
                    {
                        Debug.LogWarning(
                            "[Lavoro][Input] Nessuna ape selezionata mentre ero in attesa della workbench.");
                    }

                    CancelWorkbenchSelection();
                    BeeClickHandler.CloseOpenMenu();
                    return;
                }

                Debug.Log(
                    "[Lavoro][Input] Nessuna workbench trovata sul click corrente. Annullata la selezione workbench.");
                CancelWorkbenchSelection();
            }

            var clickedActionHandler = FindComponentInHits<BeeActionClickHandler>(hitColliders);
            if (clickedActionHandler != null)
            {
                Debug.Log("[Lavoro][Input] Trovato BeeActionClickHandler fuori dal menu prioritario.");
                clickedActionHandler.OnClicked();
                BeeClickHandler.CloseOpenMenu();
                BeeClickHandler.ClearSelection();
                return;
            }

            var clickedAction = FindComponentInHits<ActionOption>(hitColliders);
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

            var clickedQueenBee = FindComponentInHits<QueenBeeClickHandler>(hitColliders);
            if (clickedQueenBee != null)
            {
                clickedQueenBee.OnClicked();
                return;
            }

            var clickedLarva = FindComponentInHits<LarvaClickHandler>(hitColliders);
            if (clickedLarva != null)
            {
                clickedLarva.OnClicked();
                return;
            }

            var clickedBee = FindComponentInHits<BeeClickHandler>(hitColliders);
            if (clickedBee != null)
            {
                clickedBee.OnClicked();
                return;
            }

            BeeClickHandler.ClearSelection();
            QueenBeeClickHandler.ClearSelection();
            LarvaClickHandler.ClearSelection();
        }

        private void OnDestroy()
        {
            _actions?.Dispose();
        }

        // Attiva la modalita in cui il click successivo su una workbench mette in coda
        // l'azione di lavoro per l'ape indicata.
        public void BeginWorkbenchSelection(Bee.Bee bee)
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

        // Letters typed into a text field (e.g. the room code) must not trigger game shortcuts
        private void UpdateTyping()
        {
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            var typing = selected != null &&
                         selected.TryGetComponent(out TMP_InputField field) && field.isFocused;

            if (typing == _isTyping) return;

            _isTyping = typing;
            if (CurrentContext != InputContext.Chat) SwitchContext(CurrentContext);
        }

        public void SwitchContext(InputContext newContext)
        {
            CurrentContext = newContext;

            Game.Disable();
            Chat.Disable();
            MainMenu.Disable();
            EditMode.Disable();
            CellEditMode.Disable();
            FurnitureEditMode.Disable();
            WorkbenchEditMode.Disable();
            Camera.Disable();

            // Chat needs its own keys while typing; the rest comes back when typing ends
            if (_isTyping && newContext != InputContext.Chat) return;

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
        }

        private static T FindComponentInHits<T>(Collider2D[] hitColliders) where T : Component
        {
            if (hitColliders == null)
                return null;

            for (var i = 0; i < hitColliders.Length; i++)
            {
                if (hitColliders[i] == null)
                    continue;

                var component = hitColliders[i].GetComponentInParent<T>();
                if (component != null)
                    return component;
            }

            return null;
        }

        private static T FindComponentInHitsUnderRoot<T>(Collider2D[] hitColliders, Transform root) where T : Component
        {
            if (hitColliders == null || root == null)
                return null;

            for (var i = 0; i < hitColliders.Length; i++)
            {
                if (hitColliders[i] == null)
                    continue;

                var hitTransform = hitColliders[i].transform;
                if (!hitTransform.IsChildOf(root))
                    continue;

                var component = hitColliders[i].GetComponentInParent<T>();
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

            var menuRoot = BeeClickHandler.CurrentOpenMenu != null
                ? BeeClickHandler.CurrentOpenMenu.transform
                : null;

            for (var i = 0; i < hitColliders.Length; i++)
            {
                var collider = hitColliders[i];
                if (collider == null)
                    continue;

                var isUnderMenu = menuRoot != null && collider.transform.IsChildOf(menuRoot);
                Debug.Log(
                    $"[Lavoro][Input] Hit[{i}] = {collider.name} | Parent: {(collider.transform.parent != null ? collider.transform.parent.name : "None")} | SottoMenu: {isUnderMenu}");
            }
        }
    }
}