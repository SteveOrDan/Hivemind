using System.Collections.Generic;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    /// <summary>
    /// Manages hex-grid room placement.
    ///
    /// Controls — bound in the Building action map (toggled from Game map):
    ///   B (Game)  - toggle Build Mode on/off
    ///   LMB       - paint cells / undo a pending deletion
    ///   RMB       - mark confirmed cells for deletion / erase pending cells
    ///   Enter     - confirm all pending builds and deletions
    ///   Escape    - cancel everything and return to Game context
    ///
    /// Grid setup: flat-top hexagons, Cell Swizzle = YXZ.
    ///   cell.x = visual row, cell.y = visual column
    ///
    /// Dependencies: HexGrid, MouseInput, TilemapFactory, UnionFind, InputManager
    /// </summary>
    public class BuildingSystem : MonoBehaviour
    {
        // ─── Public API ────────────────────────────────────────────────────

        public bool IsBuildMode => _buildMode;
        public HashSet<Vector3Int> OccupiedCells => _occupiedCells;
        public event System.Action OnHiveChanged;

        /// <summary>
        /// Returns the Tilemap (room) that owns this confirmed cell, or null if unoccupied.
        /// Used by FurnitureSystem to verify a furniture piece fits inside a single room.
        /// </summary>
        public Tilemap GetCellRoom(Vector3Int cell) =>
            _cellToTilemap.TryGetValue(cell, out var tm) ? tm : null;

        // ─── Inspector ─────────────────────────────────────────────────────

        [Header("References")]
        [SerializeField] private Grid grid;
        [SerializeField] private RuleTile hexRuleTile;
        [Tooltip("Tilemaps whose cells can never be deleted. Assign in the Inspector.")]
        [SerializeField] private List<Tilemap> lockedTilemaps = new();

        [Header("Colors")]
        [SerializeField] private Color previewColor = new Color(1f, 1f, 0f, 0.5f);
        [SerializeField] private Color deletionColor = new Color(1f, 0f, 0f, 0.5f);
        [SerializeField] private Color availableColor = new Color(0f, 0f, 0f, 0.35f);

        // ─── Rendering ─────────────────────────────────────────────────────

        private Tilemap _previewTilemap;
        private Tilemap _deletionTilemap;
        private Tilemap _availableTilemap;
        private readonly List<Tilemap> _placedTilemaps = new();

        // ─── Hive state ────────────────────────────────────────────────────

        private readonly HashSet<Vector3Int> _occupiedCells = new();
        private readonly HashSet<Vector3Int> _lockedCells = new();
        private readonly HashSet<Vector3Int> _availableCells = new();
        private readonly HashSet<Vector3Int> _removedFromAvailable = new();
        private readonly HashSet<Vector3Int> _paintFrontier = new();
        private readonly HashSet<Vector3Int> _pendingCells = new();
        private readonly HashSet<Vector3Int> _pendingDeletions = new();
        private readonly Dictionary<Vector3Int, Tilemap> _cellToTilemap = new();
        private readonly UnionFind _hiveUF = new();

        // ─── Runtime state ─────────────────────────────────────────────────

        private bool _buildMode;
        private bool _isPainting;
        private bool _isDeleting;
        private bool _hasPainted;
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell;

        private PlayerInputActions.GameActions _gameInput;
        private PlayerInputActions.BuildingActions _buildInput;

        // ─── Lifecycle ─────────────────────────────────────────────────────

        private void Start()
        {
            foreach (Tilemap tm in grid.GetComponentsInChildren<Tilemap>())
            {
                _placedTilemaps.Add(tm);
                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                {
                    if (!tm.HasTile(cell)) continue;
                    _occupiedCells.Add(cell);
                    _cellToTilemap[cell] = tm;
                }
            }

            foreach (Tilemap tm in lockedTilemaps)
                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                    if (tm.HasTile(cell))
                        _lockedCells.Add(cell);

            foreach (Vector3Int cell in _occupiedCells)
            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                if (!_occupiedCells.Contains(n))
                    _availableCells.Add(n);

            _hiveUF.Rebuild(_occupiedCells, HexGrid.GetNeighbours);

            _availableTilemap = TilemapFactory.Create(grid.transform, "_Available", 1);
            _availableTilemap.color = availableColor;
            _previewTilemap = TilemapFactory.Create(grid.transform, "_Preview", 2);
            _previewTilemap.color = previewColor;
            _deletionTilemap = TilemapFactory.Create(grid.transform, "_Deletion", 3);
            _deletionTilemap.color = deletionColor;
            
            OnHiveChanged?.Invoke();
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
        }

        // ─── Input callbacks ───────────────────────────────────────────────

        private void OnToggleBuildMode(InputAction.CallbackContext ctx)
        {
            _buildMode = !_buildMode;
            Debug.Log($"[BuildingSystem] Build mode: {(_buildMode ? "ON" : "OFF")}");

            if (_buildMode)
            {
                InputManager.Instance.SwitchContext(InputContext.Building);
                ShowGlobalFrontier();
            }
            else
            {
                ClearAll();
                InputManager.Instance.SwitchContext(InputContext.Game);
            }
        }

        private void OnPaintStarted(InputAction.CallbackContext ctx) => _isPainting = true;
        private void OnPaintCanceled(InputAction.CallbackContext ctx) => _isPainting = false;
        private void OnDeleteStarted(InputAction.CallbackContext ctx) => _isDeleting = true;
        private void OnDeleteCanceled(InputAction.CallbackContext ctx) => _isDeleting = false;

        private void OnConfirm(InputAction.CallbackContext ctx) => ConfirmPlacement();
        private void OnCancel(InputAction.CallbackContext ctx) => CancelPlacement();

        // ─── Update — cursor tracking and per-frame paint/delete ──────────

        private void Update()
        {
            if (!_buildMode) return;

            Vector2 screenPos = _buildInput.CursorPosition.ReadValue<Vector2>();
            _hoveredCell = MouseInput.GetCell(grid, screenPos);

            if (_isPainting) TryPaintCell(_hoveredCell);
            if (_isDeleting) TryDeleteCell(_hoveredCell);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!_buildMode || grid == null) return;
            Gizmos.color = Color.cyan;
            DrawCellGizmo(_hoveredCell);
            Gizmos.color = Color.magenta;
            foreach (Vector3Int n in HexGrid.GetNeighbours(_hoveredCell))
                DrawCellGizmo(n);
        }

        private void DrawCellGizmo(Vector3Int cell)
        {
            Vector3 c = grid.GetCellCenterWorld(cell);
            float s = 0.15f;
            Gizmos.DrawLine(c + Vector3.left * s, c + Vector3.right * s);
            Gizmos.DrawLine(c + Vector3.down * s, c + Vector3.up * s);
        }
#endif

        // ─── Visual helpers ────────────────────────────────────────────────

        private void ShowGlobalFrontier()
        {
            _availableTilemap.ClearAllTiles();
            foreach (Vector3Int cell in _availableCells)
                _availableTilemap.SetTile(cell, hexRuleTile);
            _availableTilemap.RefreshAllTiles();
        }

        private void ShowPaintFrontier()
        {
            _availableTilemap.ClearAllTiles();
            foreach (Vector3Int cell in _paintFrontier)
                _availableTilemap.SetTile(cell, hexRuleTile);
            _availableTilemap.RefreshAllTiles();
        }

        private void HideAvailableSpots() => _availableTilemap.ClearAllTiles();

        // ─── LMB: paint or undo deletion ──────────────────────────────────

        private void TryPaintCell(Vector3Int cellPos)
        {
            if (_pendingDeletions.Contains(cellPos))
            {
                _pendingDeletions.Remove(cellPos);
                _deletionTilemap.SetTile(cellPos, null);
                _deletionTilemap.RefreshAllTiles();

                foreach (Vector3Int n in HexGrid.GetNeighbours(cellPos))
                {
                    if (_occupiedCells.Contains(n)) continue;
                    if (!StillBordersActiveOccupied(n)) continue;
                    _availableCells.Add(n);
                    if (!_hasPainted)
                        _availableTilemap.SetTile(n, hexRuleTile);
                }
                _availableTilemap.RefreshAllTiles();

                _lastHoveredCell = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
                return;
            }

            if (_occupiedCells.Contains(cellPos)) return;
            if (_pendingCells.Contains(cellPos)) return;

            if (!_hasPainted)
            {
                if (!_availableCells.Contains(cellPos)) return;
                ClaimCell(cellPos);
                _hasPainted = true;
                ShowPaintFrontier();
            }
            else
            {
                if (!_paintFrontier.Contains(cellPos)) return;
                if (!IsPendingBlobConnectedWith(cellPos)) return;
                ClaimCell(cellPos);
                ShowPaintFrontier();
            }
        }

        // ─── RMB: erase pending or mark for deletion ───────────────────────

        private void TryDeleteCell(Vector3Int cellPos)
        {
            if (_pendingCells.Contains(cellPos))
            {
                if (_pendingCells.Count > 1 && !IsPendingBlobConnectedWithout(cellPos))
                {
                    Debug.Log($"[BuildingSystem] Cannot erase {cellPos} — would split the pending blob.");
                    return;
                }

                ReleaseCell(cellPos);

                if (_pendingCells.Count == 0) { _hasPainted = false; ShowGlobalFrontier(); }
                else ShowPaintFrontier();
                return;
            }

            if (!_occupiedCells.Contains(cellPos)) return;
            if (_lockedCells.Contains(cellPos)) return;
            if (_pendingDeletions.Contains(cellPos)) return;
            if (cellPos == _lastHoveredCell) return;
            _lastHoveredCell = cellPos;

            if (!IsHiveConnectedWithout(cellPos))
            {
                Debug.Log($"[BuildingSystem] Cannot delete {cellPos} — would disconnect the hive.");
                return;
            }

            _pendingDeletions.Add(cellPos);
            _deletionTilemap.SetTile(cellPos, hexRuleTile);
            _deletionTilemap.RefreshAllTiles();

            foreach (Vector3Int n in HexGrid.GetNeighbours(cellPos))
            {
                if (_occupiedCells.Contains(n)) continue;
                if (StillBordersActiveOccupied(n)) continue;
                _availableCells.Remove(n);
                _paintFrontier.Remove(n);
                _availableTilemap.SetTile(n, null);
            }
            _availableTilemap.RefreshAllTiles();
        }

        // ─── Cell claim / release ──────────────────────────────────────────

        private void ClaimCell(Vector3Int cell)
        {
            _occupiedCells.Add(cell);
            _pendingCells.Add(cell);

            if (_availableCells.Remove(cell))
                _removedFromAvailable.Add(cell);
            _paintFrontier.Remove(cell);

            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                if (!_occupiedCells.Contains(n) && !_pendingCells.Contains(n))
                    _paintFrontier.Add(n);

            _previewTilemap.SetTile(cell, hexRuleTile);
            _previewTilemap.RefreshAllTiles();
        }

        private void ReleaseCell(Vector3Int cell)
        {
            _occupiedCells.Remove(cell);
            _pendingCells.Remove(cell);

            if (_removedFromAvailable.Remove(cell))
                _availableCells.Add(cell);

            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
            {
                if (_occupiedCells.Contains(n)) continue;
                if (HasPendingNeighbour(n)) _paintFrontier.Add(n);
                else _paintFrontier.Remove(n);
            }

            if (HasPendingNeighbour(cell))
                _paintFrontier.Add(cell);

            _previewTilemap.SetTile(cell, null);
            _previewTilemap.RefreshAllTiles();
        }

        // ─── Connectivity checks ───────────────────────────────────────────

        private bool IsPendingBlobConnectedWith(Vector3Int candidate)
        {
            if (_pendingCells.Count == 0) return true;

            var testSet = new HashSet<Vector3Int>(_pendingCells) { candidate };

            Vector3Int start = candidate;
            foreach (var c in _pendingCells) { start = c; break; }

            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector3Int cur = queue.Dequeue();
                foreach (Vector3Int n in HexGrid.GetNeighbours(cur))
                {
                    if (!testSet.Contains(n)) continue;
                    if (_pendingDeletions.Contains(n)) continue;
                    if (visited.Add(n)) queue.Enqueue(n);
                }
            }

            return visited.Count == testSet.Count;
        }

        private bool IsPendingBlobConnectedWithout(Vector3Int cellToRemove)
        {
            var surviving = new HashSet<Vector3Int>(_pendingCells);
            surviving.Remove(cellToRemove);

            if (surviving.Count == 0) return true;

            Vector3Int start = default;
            foreach (var c in surviving) { start = c; break; }

            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var n in HexGrid.GetNeighbours(cur))
                {
                    if (!surviving.Contains(n)) continue;
                    if (_pendingDeletions.Contains(n)) continue;
                    if (visited.Add(n)) queue.Enqueue(n);
                }
            }

            if (visited.Count != surviving.Count) return false;

            foreach (var cell in surviving)
            foreach (var n in HexGrid.GetNeighbours(cell))
                if (_occupiedCells.Contains(n) && !_pendingCells.Contains(n))
                    return true;

            return false;
        }

        // Local BFS — stops as soon as all direct neighbours are found.
        // O(local neighbourhood) average, O(n) worst case (thin corridor).
        private bool IsHiveConnectedWithout(Vector3Int cellToRemove)
        {
            var targets = new List<Vector3Int>();
            foreach (Vector3Int n in HexGrid.GetNeighbours(cellToRemove))
                if (_occupiedCells.Contains(n) && !_pendingDeletions.Contains(n))
                    targets.Add(n);

            if (targets.Count <= 1) return true;

            var remaining = new HashSet<Vector3Int>(targets);
            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();

            queue.Enqueue(targets[0]);
            visited.Add(targets[0]);
            remaining.Remove(targets[0]);

            while (queue.Count > 0 && remaining.Count > 0)
            {
                Vector3Int cur = queue.Dequeue();
                foreach (Vector3Int n in HexGrid.GetNeighbours(cur))
                {
                    if (n == cellToRemove) continue;
                    if (!_occupiedCells.Contains(n)) continue;
                    if (_pendingDeletions.Contains(n)) continue;
                    remaining.Remove(n);
                    if (visited.Add(n)) queue.Enqueue(n);
                }
            }

            return remaining.Count == 0;
        }

        // ─── Confirm / Cancel / Clear ──────────────────────────────────────

        private void ConfirmPlacement()
        {
            if (_pendingCells.Count == 0 && _pendingDeletions.Count == 0)
            {
                Debug.Log("[BuildingSystem] Nothing to confirm.");
                return;
            }

            int deleteCount = _pendingDeletions.Count;
            int buildCount = _pendingCells.Count;

            // Track which tilemaps lose cells so we can check them for splits afterward
            var affectedTilemaps = new HashSet<Tilemap>();

            foreach (Vector3Int cell in _pendingDeletions)
            {
                if (_cellToTilemap.TryGetValue(cell, out Tilemap owner))
                {
                    affectedTilemaps.Add(owner);
                    owner.SetTile(cell, null);
                    _cellToTilemap.Remove(cell);
                }
                _occupiedCells.Remove(cell);

                if (HasOccupiedNeighbour(cell))
                    _availableCells.Add(cell);
                foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                    if (!_occupiedCells.Contains(n) && !HasOccupiedNeighbour(n))
                        _availableCells.Remove(n);
            }

            CleanUpEmptyTilemaps();
            _deletionTilemap.ClearAllTiles();
            _pendingDeletions.Clear();

            if (deleteCount > 0)
            {
                SplitDisconnectedRooms(affectedTilemaps);
                _hiveUF.Rebuild(_occupiedCells, HexGrid.GetNeighbours);
            }

            if (_pendingCells.Count > 0)
            {
                int idx = _placedTilemaps.Count;
                Tilemap newMap = TilemapFactory.Create(grid.transform, $"Room_{idx}", 0);

                foreach (Vector3Int cell in _pendingCells)
                {
                    newMap.SetTile(cell, hexRuleTile);
                    _cellToTilemap[cell] = newMap;
                    _hiveUF.Add(cell);
                    foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                        if (_cellToTilemap.ContainsKey(n))
                            _hiveUF.Union(cell, n);
                }

                _placedTilemaps.Add(newMap);

                foreach (Vector3Int cell in _paintFrontier)
                    _availableCells.Add(cell);
            }

            foreach (Tilemap tm in _placedTilemaps) tm.RefreshAllTiles();

            _pendingCells.Clear();
            _paintFrontier.Clear();
            _removedFromAvailable.Clear();
            _hasPainted = false;
            _previewTilemap.ClearAllTiles();

            ShowGlobalFrontier();
            Debug.Log($"[BuildingSystem] Confirmed. Built: {buildCount}  Deleted: {deleteCount}  Rooms: {_placedTilemaps.Count}");
            
            OnHiveChanged?.Invoke();
        }

        private void CancelPlacement()
        {
            // Restore frontier neighbours hidden by pending deletions BEFORE clearing them.
            // HasOccupiedNeighbour needs the deleted cells still in _occupiedCells.
            foreach (Vector3Int cell in _pendingDeletions)
                foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                {
                    if (_occupiedCells.Contains(n)) continue;
                    if (HasOccupiedNeighbour(n))
                        _availableCells.Add(n);
                }

            _pendingDeletions.Clear();
            _deletionTilemap.ClearAllTiles();

            var toRelease = new List<Vector3Int>(_pendingCells);
            foreach (Vector3Int cell in toRelease) ReleaseCell(cell);

            _paintFrontier.Clear();
            _removedFromAvailable.Clear();
            _hasPainted = false;
            _isPainting = false;
            _isDeleting = false;
            _previewTilemap.ClearAllTiles();

            ShowGlobalFrontier();
            Debug.Log("[BuildingSystem] Cancelled.");
        }

        private void ClearAll()
        {
            CancelPlacement();
            HideAvailableSpots();
        }

        // ─── Adjacency helpers ─────────────────────────────────────────────

        private bool HasOccupiedNeighbour(Vector3Int cell)
        {
            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                if (_occupiedCells.Contains(n)) return true;
            return false;
        }

        private bool HasPendingNeighbour(Vector3Int cell)
        {
            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                if (_pendingCells.Contains(n)) return true;
            return false;
        }

        private bool StillBordersActiveOccupied(Vector3Int cell)
        {
            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                if (_occupiedCells.Contains(n) && !_pendingDeletions.Contains(n)) return true;
            return false;
        }

        // After deletions, check each affected Tilemap for disconnected components.
        // The largest component stays in the original Tilemap; each smaller component
        // gets moved to a new Tilemap so every room is always one connected piece.
        private void SplitDisconnectedRooms(HashSet<Tilemap> affectedTilemaps)
        {
            foreach (Tilemap tm in affectedTilemaps)
            {
                var remaining = new HashSet<Vector3Int>();
                foreach (var kv in _cellToTilemap)
                    if (kv.Value == tm) remaining.Add(kv.Key);

                if (remaining.Count == 0) continue;

                var unvisited = new HashSet<Vector3Int>(remaining);
                var components = new List<HashSet<Vector3Int>>();

                while (unvisited.Count > 0)
                {
                    var component = new HashSet<Vector3Int>();
                    var queue = new Queue<Vector3Int>();

                    Vector3Int start = default;
                    foreach (var c in unvisited) { start = c; break; }

                    queue.Enqueue(start);
                    component.Add(start);
                    unvisited.Remove(start);

                    while (queue.Count > 0)
                    {
                        Vector3Int cur = queue.Dequeue();
                        foreach (Vector3Int n in HexGrid.GetNeighbours(cur))
                        {
                            if (!unvisited.Contains(n)) continue;
                            unvisited.Remove(n);
                            component.Add(n);
                            queue.Enqueue(n);
                        }
                    }

                    components.Add(component);
                }

                if (components.Count <= 1) continue;

                components.Sort((a, b) => b.Count.CompareTo(a.Count));

                for (int i = 1; i < components.Count; i++)
                {
                    int idx = _placedTilemaps.Count;
                    Tilemap newMap = TilemapFactory.Create(grid.transform, $"Room_{idx}", 0);
                    _placedTilemaps.Add(newMap);

                    foreach (Vector3Int cell in components[i])
                    {
                        tm.SetTile(cell, null);
                        newMap.SetTile(cell, hexRuleTile);
                        _cellToTilemap[cell] = newMap;
                    }

                    newMap.RefreshAllTiles();
                    Debug.Log($"[BuildingSystem] Split room into {newMap.name} ({components[i].Count} cells)");
                }

                tm.RefreshAllTiles();
            }
        }

        private void CleanUpEmptyTilemaps()
        {
            for (int i = _placedTilemaps.Count - 1; i >= 0; i--)
            {
                if (_placedTilemaps[i].GetUsedTilesCount() == 0)
                {
                    Destroy(_placedTilemaps[i].gameObject);
                    _placedTilemaps.RemoveAt(i);
                }
            }
        }

        public void LockTilemap(Tilemap tm)
        {
            foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(cell))
                    _lockedCells.Add(cell);
        }
    }
}