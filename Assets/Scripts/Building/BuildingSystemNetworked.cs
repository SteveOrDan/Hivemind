using System.Collections.Generic;
using Input;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    public enum PlayerNumTag
    {
        P1,
        P2,
        P3,
        P4
    }
    
    public class BuildingSystemNetworked : MonoBehaviour
    {
        // ─── Public API ────────────────────────────────────────────────────

        public static BuildingSystemNetworked Instance { get; private set; }
        
        public bool IsInitialized { get; private set; }
        public bool IsBuildMode => _buildMode;
        public HashSet<Vector3Int> OccupiedCells => _occupiedCells;
        public Tilemap GetCellRoom(Vector3Int cell) => _cellToTilemap.GetValueOrDefault(cell);
        
        [HideInInspector] public UnityEvent onHiveChanged = new();

        // ─── Inspector ─────────────────────────────────────────────────────

        [Header("References")]
        [SerializeField] private Grid grid;
        [SerializeField] private RuleTile hexRuleTile;
        [Tooltip("Tilemaps whose cells can never be deleted. Assign in the Inspector.")]
        [SerializeField] private List<Tilemap> lockedTilemaps = new();

        [Header("Colors")]
        [SerializeField] private Color previewColor = new(1f, 1f, 0f, 0.5f);
        [SerializeField] private Color deletionColor = new(1f, 0f, 0f, 0.5f);
        [SerializeField] private Color availableColor = new(0f, 0f, 0f, 0.35f);

        // ─── Rendering ─────────────────────────────────────────────────────
        
        /// Cells to be added (Before confirming)
        private Tilemap _previewTilemap;
        /// Cells to be removed (Before confirming)
        private Tilemap[] _deletionTilemap = new Tilemap[4];
        /// Borders (Starting points for building)
        private Tilemap[] _availableTilemap = new Tilemap[4];
        /// List of all created tilemaps
        private readonly List<Tilemap> _placedTilemaps = new();
        
        // ─── Hive state ────────────────────────────────────────────────────
        
        /// The whole hive (visible)
        private readonly HashSet<Vector3Int> _occupiedCells = new();
        /// Non deletable cells
        private readonly HashSet<Vector3Int> _lockedCells = new();
        /// Basically the borders
        private readonly HashSet<Vector3Int> _availableCells = new();
        /// Cells to rollback when they become available after being unavailable
        private readonly HashSet<Vector3Int> _removedFromAvailable = new();
        /// The available cells when starting to build (Updated on new cell painted)
        private readonly HashSet<Vector3Int> _paintFrontier = new();
        /// Basically the _previewTilemap but as HashSet of positions
        private readonly HashSet<Vector3Int> _pendingCells = new();
        /// Basically the _deletionTilemap but as HashSet of positions
        private readonly HashSet<Vector3Int> _pendingDeletions = new();
        
        /// Cell's position -> Cell's tilemap
        private readonly Dictionary<Vector3Int, Tilemap> _cellToTilemap = new();
        
        private readonly UnionFind unionFind = new();
        
        // ─── Hive state networked ──────────────────────────────────────────

        /// Map from player ID to list of starting points for construction
        private Dictionary<ulong, HashSet<Vector3Int>> _playerIdToAvailableCells = new();
        /// The player ID I am building for. Set when starting the painting based on _playerIdToAvailableCells
        private ulong _playerIdBuildingFor;
        
        // ─── Runtime state ─────────────────────────────────────────────────

        private bool _buildMode;
        private bool _isPainting;
        private bool _isDeleting;
        private bool _hasPainted;
        
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell;
        
        // Currently selected target player (scroll wheel cycles this)
        private ulong _currentTargetId;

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

        // Called once by HiveLoader.BuildHives() when all hives are ready at session start
        public void OnHivesLoaded()
        {
            _currentTargetId = NetworkManager.Singleton.LocalClientId;
            
            foreach (ulong playerId in HiveRegistry.GetAllPlayerIds())
                RegisterPlayerHive(playerId);

            IsInitialized = true;
            onHiveChanged?.Invoke();

            Debug.Log("[BuildingSystem] All hives loaded, building system initialized.");
        }

        // Called when a new player joins mid-session and their hive is built
        public void OnPlayerHiveAdded(ulong playerId)
        {
            RegisterPlayerHive(playerId);
            
            onHiveChanged?.Invoke();

            Debug.Log($"[BuildingSystem] Hive added for player {playerId}.");
        }

        /// Set up building system's variables by accessing HiveRegistry
        private void RegisterPlayerHive(ulong playerId)
        {
            if (!HiveRegistry.TryGet(playerId, out var entry))
            {
                Debug.LogError($"[BuildingSystem] RegisterPlayerHive called for unregistered player {playerId}.");
                return;
            }

            PlayerHive playerHive = entry.PlayerHive;

            foreach (Tilemap tm in playerHive.roomsParent.GetComponentsInChildren<Tilemap>())
            {
                _placedTilemaps.Add(tm);
                tm.CompressBounds();

                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                {
                    Vector3Int newCell = (Vector3Int)HiveMerger.AxialToOddQ(HiveMerger.OddQToAxial((Vector2Int)cell) + entry.AxialOffset);
                    
                    if (!tm.HasTile(newCell)) continue;
                    _occupiedCells.Add(newCell);
                    _cellToTilemap[newCell] = tm;
                }
            }

            foreach (Tilemap tm in lockedTilemaps)
            {
                if (!HiveRegistry.TryGetOwner(tm, out ulong owner) || owner != playerId) continue;
                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                    if (tm.HasTile(cell)) _lockedCells.Add(cell);
            }

            // TODO: Should be done in a separate function to avoid using wrong occupied cells
            var availableForPlayer = new HashSet<Vector3Int>();
            foreach (Vector3Int cell in _occupiedCells)
            {
                if (_cellToTilemap.TryGetValue(cell, out var ownerTm) &&
                    HiveRegistry.TryGetOwner(ownerTm, out ulong cellOwner) &&
                    cellOwner != playerId) continue;

                foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                    if (!_occupiedCells.Contains(n))
                        availableForPlayer.Add(n);
            }

            _playerIdToAvailableCells[playerId] = availableForPlayer;

            playerHive.SetPlayerNumTag(entry.PlayerNumTag);
        }

        #region Input Manager Callbacks

        private void OnToggleBuildMode(InputAction.CallbackContext ctx)
        {
            _buildMode = !_buildMode;
            Debug.Log($"[BuildingSystem] Build mode: {(_buildMode ? "ON" : "OFF")}");

            if (_buildMode)
            {
                // Sync with all other players' build interface
                BuildingNetworkManager.Instance.EnterBuildMode();
                
                InputManager.Instance.SwitchContext(InputContext.Building);
            }
            else
            {
                // Hide all players' build interface
                // TODO: Implement
                // BuildingNetworkManager.Instance.ExitBuildMode();
                
                InputManager.Instance.SwitchContext(InputContext.Game);
            }
        }
        
        private void OnPaintStarted(InputAction.CallbackContext ctx)  => _isPainting = true;
        private void OnPaintCanceled(InputAction.CallbackContext ctx)  => _isPainting = false;
        private void OnDeleteStarted(InputAction.CallbackContext ctx)  => _isDeleting = true;
        private void OnDeleteCanceled(InputAction.CallbackContext ctx) => _isDeleting = false;
        private void OnConfirm(InputAction.CallbackContext ctx) => ConfirmPlacement();
        private void OnCancel(InputAction.CallbackContext ctx)  => CancelPlacement();
        
        private void OnScrollBuildTarget(InputAction.CallbackContext ctx)
        {
            // If not connected or alone -> return
            if (!IsInitialized || HiveRegistry.GetAllPlayerIds().Count <= 1) return;

            // Cannot switch target while cells are pending (enforced server-side too)
            // ulong localId = NetworkManager.Singleton.LocalClientId;
            // if (_pendingByBuilder.TryGetValue(localId, out var myPending) && myPending.Count > 0)
            //     return;
            // if (_deletionsByBuilder.TryGetValue(localId, out var myDeletions) && myDeletions.Count > 0)
            //     return;

            float scroll = ctx.ReadValue<Vector2>().y;
            if (scroll == 0f) return;

            var playerIds = new List<ulong>(HiveRegistry.GetAllPlayerIds());
            if (playerIds.Count <= 1) return;

            int currentIdx = playerIds.IndexOf(_currentTargetId);
            if (currentIdx < 0) currentIdx = 0;

            int dir = scroll > 0f ? 1 : -1;
            int newIdx = (currentIdx + dir + playerIds.Count) % playerIds.Count;
            ulong newTarget = playerIds[newIdx];

            if (newTarget == _currentTargetId) return;

            _currentTargetId = newTarget;
            ShowAvailableCells();

            Debug.Log($"[BuildingSystem] Build target → player {_currentTargetId}");
        }

        #endregion

        private void ConfirmPlacement()
        {
            // TODO: Implement
        }

        private void CancelPlacement()
        {
            // TODO: Implement
        }

        /// <summary>
        /// Computes and caches the available cells for the given target player.
        /// A cell is available if:
        ///   1. It is not occupied by any confirmed cell.
        ///   2. It is adjacent to at least one confirmed cell belonging to the target player.
        /// This is the single-player / pre-multiplayer version.
        /// Pending additions and pending deletions are not yet considered here.
        /// </summary>
        private void ComputeAvailableCells(ulong targetPlayerId)
        {
            var available = new HashSet<Vector3Int>();
 
            foreach (var (cell, tilemap) in _cellToTilemap)
            {
                // Only consider cells that belong to the target player
                if (!HiveRegistry.TryGetOwner(tilemap, out ulong owner)) continue;
                if (owner != targetPlayerId) continue;
 
                foreach (Vector3Int neighbor in HexGrid.GetNeighbours(cell))
                {
                    if (!_occupiedCells.Contains(neighbor))
                        available.Add(neighbor);
                }
            }

            _playerIdToAvailableCells[targetPlayerId] = available;
        }
 
        /// <summary>
        /// Clears the available tilemap of the previously selected target and renders
        /// the available cells of the current target onto their availableTilemap.
        /// Should be called whenever _currentTargetId changes or the hive state changes.
        /// </summary>
        private void ShowAvailableCells()
        {
            // Clear all available tilemaps first to avoid stale overlays
            foreach (ulong playerId in HiveRegistry.GetAllPlayerIds())
            {
                if (!HiveRegistry.TryGet(playerId, out var entry)) continue;
                entry.PlayerHive.availableTilemap.ClearAllTiles();
            }
 
            if (!HiveRegistry.TryGet(_currentTargetId, out var targetEntry)) return;
 
            if (!_playerIdToAvailableCells.TryGetValue(_currentTargetId, out var cells)) return;
 
            Tilemap availableTilemap = targetEntry.PlayerHive.availableTilemap;
 
            foreach (Vector3Int cell in cells)
                availableTilemap.SetTile(cell, hexRuleTile);
        }
        
        private void Update()
        {
            if (Keyboard.current.oKey.wasPressedThisFrame)
            {
                Debug.Log("Checking occupied cells");
                foreach (var cell in _occupiedCells)
                {
                    Debug.Log($"Occupied cell: {cell.x}, {cell.y}, {cell.z}");
                }
            }
            
            if (!_buildMode) return;

            Vector2 screenPos = _buildInput.CursorPosition.ReadValue<Vector2>();
            _hoveredCell = MouseInput.GetCell(grid, screenPos);

            if (_isPainting) HandlePaintInput();
            // if (_isDeleting) HandleDeleteInput();
        }
        
        private void HandlePaintInput()
        {
            if (_hoveredCell == _lastHoveredCell) return;

            // LMB on a deletion mark -> unmark it
            ulong localId = NetworkManager.Singleton.LocalClientId;

            // TODO: Implement proper check
            bool isCellInMyDeletions = true;
            if (isCellInMyDeletions)
            {
                _lastHoveredCell = _hoveredCell;
                // BuildingNetworkManager.Instance.TryUnmarkDeletion(_hoveredCell);
                // return;
            }

            // LMB on an available cell -> paint
            // TODO: Implement proper check
            bool isAvailable = true;
            if (isAvailable)
            {
                _lastHoveredCell = _hoveredCell;
                // BuildingNetworkManager.Instance.TryPaintCell(_hoveredCell);
            }
        }

        #region Network Callbacks

        /// <summary>
        /// Fired when any player enters build mode. The snapshot contains the current
        /// pending state of all active builders so the entering player is in sync.
        /// </summary>
        public void OnNetworkBuildModeEntered(ulong builderId, string snapshotJson)
        {
            ulong localId = NetworkManager.Singleton.LocalClientId;

            // Apply snapshot only for the local player entering build mode
            if (builderId == localId)
            {
                Debug.Log("Showing available cells");
                _currentTargetId = localId;
                SetOverlaysVisible(true);
                ApplyBuildModeSnapshot(snapshotJson);
                ShowAvailableCells();
            }
        }

        #endregion
        
        private void ApplyBuildModeSnapshot(string snapshotJson)
        {
            // TODO: Clear existing overlays
            
            // Deserialize snapshot
            var snapshot = BuildingNetworkManager.DeserializeSnapshot(snapshotJson);
            if (snapshot == null) return;

            // TODO: Build what the player needs to see based on the snapshot
            
        }
        
        private void SetOverlaysVisible(bool visible)
        {
            // TODO: Show/Hide the correct tilemaps (Preview and deletions of other players)
        }
    }
}