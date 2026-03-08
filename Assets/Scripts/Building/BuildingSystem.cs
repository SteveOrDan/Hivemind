using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    /// <summary>
    /// Manages hex-grid room placement.
    ///
    /// Controls (Build Mode only):
    ///   B       - toggle Build Mode
    ///   LMB     - paint cells / undo a pending deletion
    ///   RMB     - mark confirmed cells for deletion / erase pending cells
    ///   Enter   - confirm all pending builds and deletions
    ///   Escape  - cancel everything
    ///
    /// Grid setup: flat-top hexagons, Cell Swizzle = YXZ.
    ///   cell.x = visual row, cell.y = visual column
    ///
    /// Dependencies: HexGrid, MouseInput, TilemapFactory, UnionFind
    /// </summary>
    public class BuildingSystem : MonoBehaviour
    {
        // Public API consumed by FurnitureSystem
        public bool IsBuildMode => _buildMode;
        public HashSet<Vector3Int> OccupiedCells => _occupiedCells;

        /// <summary>
        /// Returns the Tilemap (room) that owns this confirmed cell, or null if unoccupied.
        /// Used by FurnitureSystem to verify a furniture piece fits inside a single room.
        /// </summary>
        public Tilemap GetCellRoom(Vector3Int cell) =>
            _cellToTilemap.TryGetValue(cell, out var tm) ? tm : null;

        [Header("References")]
        [SerializeField] private Grid grid;
        [SerializeField] private RuleTile hexRuleTile;
        [Tooltip("Tilemaps whose cells can never be deleted. Assign in the Inspector.")]
        [SerializeField] private List<Tilemap> lockedTilemaps = new();

        [Header("Colors")]
        [SerializeField] private Color previewColor   = new Color(1f, 1f, 0f, 0.5f);
        [SerializeField] private Color deletionColor  = new Color(1f, 0f, 0f, 0.5f);
        [SerializeField] private Color availableColor = new Color(0f, 0f, 0f, 0.35f);

        // Tilemaps used ONLY for rendering, never for logic
        private Tilemap _previewTilemap;
        private Tilemap _deletionTilemap;
        private Tilemap _availableTilemap;
        private readonly List<Tilemap> _placedTilemaps = new();

        // Hive state
        private readonly HashSet<Vector3Int> _occupiedCells        = new();
        private readonly HashSet<Vector3Int> _lockedCells          = new();
        private readonly HashSet<Vector3Int> _availableCells       = new();
        private readonly HashSet<Vector3Int> _removedFromAvailable = new();
        private readonly HashSet<Vector3Int> _paintFrontier        = new();
        private readonly HashSet<Vector3Int> _pendingCells         = new();
        private readonly HashSet<Vector3Int> _pendingDeletions     = new();
        private readonly Dictionary<Vector3Int, Tilemap> _cellToTilemap = new();
        private readonly UnionFind _hiveUf = new();

        // Input state
        private bool _buildMode;
        private bool _isPainting;
        private bool _isDeleting;
        private bool _hasPainted;
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell;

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

            _hiveUf.Rebuild(_occupiedCells, HexGrid.GetNeighbours);

            _availableTilemap = TilemapFactory.Create(grid.transform, "_Available", 1);
            _availableTilemap.color = availableColor;
            _previewTilemap = TilemapFactory.Create(grid.transform, "_Preview", 2);
            _previewTilemap.color = previewColor;
            _deletionTilemap = TilemapFactory.Create(grid.transform, "_Deletion", 3);
            _deletionTilemap.color = deletionColor;
        }

        private void Update()
        {
            var kb    = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (kb.bKey.wasPressedThisFrame)
            {
                _buildMode = !_buildMode;
                Debug.Log($"[BuildingSystem] Build mode: {(_buildMode ? "ON" : "OFF")}");
                if (_buildMode) ShowGlobalFrontier();
                else ClearAll();
            }

            if (!_buildMode) return;

            if (kb.enterKey.wasPressedThisFrame)  ConfirmPlacement();
            if (kb.escapeKey.wasPressedThisFrame) CancelPlacement();

            if (mouse.leftButton.wasPressedThisFrame)  _isPainting = true;
            if (mouse.leftButton.wasReleasedThisFrame)  _isPainting = false;
            if (mouse.rightButton.wasPressedThisFrame)  _isDeleting = true;
            if (mouse.rightButton.wasReleasedThisFrame) _isDeleting = false;

            _hoveredCell = MouseInput.GetCell(grid);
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
            // Undo a pending deletion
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
            if (_pendingCells.Contains(cellPos))  return;

            if (!_hasPainted)
            {
                if (!_availableCells.Contains(cellPos)) return;
                ClaimCell(cellPos);
                _hasPainted = true;
                ShowPaintFrontier();
            }
            else
            {
                if (!_paintFrontier.Contains(cellPos))  return;
                if (!IsPendingBlobConnectedWith(cellPos)) return;
                ClaimCell(cellPos);
                ShowPaintFrontier();
            }
        }

        // ─── RMB: erase pending or mark for deletion ───────────────────────

        private void TryDeleteCell(Vector3Int cellPos)
        {
            // Erase a pending build cell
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

            // Mark a confirmed cell for deletion
            if (!_occupiedCells.Contains(cellPos))  return;
            if (_lockedCells.Contains(cellPos))      return;
            if (_pendingDeletions.Contains(cellPos)) return;
            if (cellPos == _lastHoveredCell)         return;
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

        // Marks a cell as pending. Maintains both frontiers incrementally — O(6).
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

        // Undoes a ClaimCell. Restores only cells that were previously in _availableCells.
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

        // Before adding a cell: verifies the pending blob stays one connected
        // piece with the candidate included. Treats pending deletions as walls.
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

        // Before erasing a pending cell: verifies the remaining blob stays
        // connected and still touches the confirmed hive.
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

        // Before marking a confirmed cell for deletion: checks the hive stays connected.
        //
        // Local BFS: collect the direct neighbours of the removed cell, BFS from
        // neighbour[0] and stop as soon as all others are reached. In a dense hive
        // this exits after visiting only the local neighbourhood.
        // Worst case (thin corridor) is O(n), average case is O(local neighbourhood).
        private bool IsHiveConnectedWithout(Vector3Int cellToRemove)
        {
            var targets = new List<Vector3Int>();
            foreach (Vector3Int n in HexGrid.GetNeighbours(cellToRemove))
                if (_occupiedCells.Contains(n) && !_pendingDeletions.Contains(n))
                    targets.Add(n);

            if (targets.Count <= 1) return true;

            var remaining = new HashSet<Vector3Int>(targets);
            var visited   = new HashSet<Vector3Int>();
            var queue     = new Queue<Vector3Int>();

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
            int buildCount  = _pendingCells.Count;

            foreach (Vector3Int cell in _pendingDeletions)
            {
                if (_cellToTilemap.TryGetValue(cell, out Tilemap owner))
                {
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
                _hiveUf.Rebuild(_occupiedCells, HexGrid.GetNeighbours);

            if (_pendingCells.Count > 0)
            {
                int idx = _placedTilemaps.Count;
                Tilemap newMap = TilemapFactory.Create(grid.transform, $"Room_{idx}", 0);

                foreach (Vector3Int cell in _pendingCells)
                {
                    newMap.SetTile(cell, hexRuleTile);
                    _cellToTilemap[cell] = newMap;
                    _hiveUf.Add(cell);
                    foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                        if (_cellToTilemap.ContainsKey(n))
                            _hiveUf.Union(cell, n);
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
            foreach (Vector3Int cell in _pendingCells)
                _occupiedCells.Remove(cell);

            _pendingCells.Clear();
            _pendingDeletions.Clear();
            _paintFrontier.Clear();
            _removedFromAvailable.Clear();
            _hasPainted = false;
            _isPainting = false;
            _isDeleting = false;
            _previewTilemap.ClearAllTiles();
            _deletionTilemap.ClearAllTiles();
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

        // True if the cell borders at least one confirmed cell NOT pending deletion.
        private bool StillBordersActiveOccupied(Vector3Int cell)
        {
            foreach (Vector3Int n in HexGrid.GetNeighbours(cell))
                if (_occupiedCells.Contains(n) && !_pendingDeletions.Contains(n)) return true;
            return false;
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

        // Allow external systems to lock additional rooms at runtime
        public void LockTilemap(Tilemap tm)
        {
            foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(cell))
                    _lockedCells.Add(cell);
        }
    }
}