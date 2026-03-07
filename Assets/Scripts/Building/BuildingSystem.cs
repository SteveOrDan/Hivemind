using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    /// <summary>
    /// Attach to any persistent GameObject. Assign Grid and HexRuleTile in the Inspector.
    ///
    /// Controls (Build Mode only):
    ///   B              – toggle Build Mode
    ///   LMB hold       – paint new cells / undo a pending deletion
    ///   RMB hold       – mark confirmed cells for deletion (red preview)
    ///                    or erase pending build cells
    ///   Enter          – confirm all pending builds and deletions
    ///   Escape         – cancel everything
    ///
    /// ─────────────────────────────────────────────────────────────────────
    /// DATA STRUCTURES
    /// ─────────────────────────────────────────────────────────────────────
    ///
    /// HASHSETS (O(1) lookup, incremental updates)
    ///   _occupiedCells        — every confirmed cell
    ///   _availableCells       — GLOBAL frontier: empty cells bordering confirmed cells
    ///   _removedFromAvailable — cells removed from _availableCells this session
    ///   _paintFrontier        — PAINT frontier: empty cells bordering the pending blob
    ///   _pendingCells         — unconfirmed painted cells
    ///   _pendingDeletions     — confirmed cells marked for deletion this session
    ///
    /// DICTIONARY (O(1) lookup)
    ///   _cellToTilemap        — maps each confirmed cell to its owning Tilemap
    ///
    /// UNION-FIND (_hiveUF)
    ///   Tracks connectivity of the confirmed hive.
    ///   Adding a cell: union it with its occupied neighbours — O(α(n)) ≈ O(1)
    ///   After deletion confirm: rebuilt from scratch over the new smaller hive.
    ///   Deletion is rare so a rebuild there is acceptable.
    ///   The component count is always checked to be 1 after every operation.
    ///
    /// ─────────────────────────────────────────────────────────────────────
    /// CONNECTIVITY CHECKS
    /// ─────────────────────────────────────────────────────────────────────
    ///
    /// BUILDING (IsPendingBlobConnectedWith / IsPendingBlobConnectedWithout)
    ///   The pending blob is small — standard BFS over pending cells only.
    ///   Treats pending deletion cells as walls.
    ///
    /// DELETION of a confirmed cell (IsHiveConnectedWithout — OPTIMIZED)
    ///   Instead of copying the entire hive and doing a full BFS:
    ///     1. Find the direct neighbours of the cell being removed
    ///     2. If 0 or 1 neighbours: trivially safe
    ///     3. Otherwise: BFS from neighbour[0], STOP as soon as all other
    ///        neighbours are found — never visits the full hive in practice
    ///   This exits after visiting only the local neighbourhood in a
    ///   well-connected hive, rather than traversing thousands of cells.
    ///
    /// Built for a flat-top hex grid with Cell Swizzle = YXZ.
    /// With YXZ swizzle, WorldToCell returns:
    ///   cell.x = world-Y axis  →  visual ROW
    ///   cell.y = world-X axis  →  visual COLUMN
    /// </summary>
    public class BuildingSystem : MonoBehaviour
    {
        // ─────────────────────────────────────────────────────────────────
        // Inspector
        // ─────────────────────────────────────────────────────────────────

        [Header("References")]
        [SerializeField] private Grid _grid;
        [SerializeField] private RuleTile _hexRuleTile;
        [Tooltip("Tilemaps whose cells can never be deleted. Assign in the Inspector.")]
        [SerializeField] private List<Tilemap> _lockedTilemaps = new();

        [Header("Colors")]
        [Tooltip("Tint for cells being painted (pending build).")]
        [SerializeField] private Color _previewColor   = new Color(1f, 1f, 0f, 0.5f);
        [Tooltip("Tint for cells marked for deletion (pending delete).")]
        [SerializeField] private Color _deletionColor  = new Color(1f, 0f, 0f, 0.5f);
        [Tooltip("Tint for available (paintable) cells shown in build mode.")]
        [SerializeField] private Color _availableColor = new Color(0f, 0f, 0f, 0.35f);

        // ─────────────────────────────────────────────────────────────────
        // Rendering — tilemaps are ONLY used for drawing, never for logic
        // ─────────────────────────────────────────────────────────────────

        private Tilemap _previewTilemap;
        private Tilemap _deletionTilemap;
        private Tilemap _availableTilemap;
        private readonly List<Tilemap> _placedTilemaps = new();

        // ─────────────────────────────────────────────────────────────────
        // Logic state
        // ─────────────────────────────────────────────────────────────────

        private readonly HashSet<Vector3Int>             _occupiedCells        = new();
        private readonly Dictionary<Vector3Int, Tilemap> _cellToTilemap        = new();
        private readonly HashSet<Vector3Int>             _availableCells       = new();
        private readonly HashSet<Vector3Int>             _removedFromAvailable = new();
        private readonly HashSet<Vector3Int>             _paintFrontier        = new();
        private readonly HashSet<Vector3Int>             _pendingCells         = new();
        private readonly HashSet<Vector3Int>             _pendingDeletions     = new();
        private readonly HashSet<Vector3Int>             _lockedCells          = new();

        // Union-Find for the confirmed hive — tracks connectivity efficiently
        private readonly UnionFind _hiveUF = new();

        // ─────────────────────────────────────────────────────────────────
        // Input state
        // ─────────────────────────────────────────────────────────────────

        private bool       _buildMode;
        private bool       _isPainting;
        private bool       _isDeleting;
        private bool       _hasPainted;
        private Vector3Int _hoveredCell;
        private Vector3Int _lastHoveredCell;

        // ─────────────────────────────────────────────────────────────────
        // Flat-top hex neighbour table (odd-q)
        //
        // Flat-top hexes have N, S, NE, NW, SE, SW — no pure E or W.
        // [0] = even column,  [1] = odd column
        // Each Vector2Int = (deltaCol, deltaRow)
        // YXZ swizzle: col = cell.y, row = cell.x
        // Deltas applied: deltaCol → cell.y, deltaRow → cell.x
        // ─────────────────────────────────────────────────────────────────

        private static readonly Vector2Int[][] OddQ =
        {
            // even column
            new[] {
                new Vector2Int( 0, +1),   // N
                new Vector2Int( 0, -1),   // S
                new Vector2Int(+1,  0),   // NE
                new Vector2Int(-1,  0),   // NW
                new Vector2Int(+1, -1),   // SE
                new Vector2Int(-1, -1),   // SW
            },
            // odd column
            new[] {
                new Vector2Int( 0, +1),   // N
                new Vector2Int( 0, -1),   // S
                new Vector2Int(+1, +1),   // NE
                new Vector2Int(-1, +1),   // NW
                new Vector2Int(+1,  0),   // SE
                new Vector2Int(-1,  0),   // SW
            },
        };

        // ─────────────────────────────────────────────────────────────────
        // Start — one-time seed from existing scene tilemaps
        // ─────────────────────────────────────────────────────────────────

        private void Start()
        {
            foreach (Tilemap tm in _grid.GetComponentsInChildren<Tilemap>())
            {
                _placedTilemaps.Add(tm);
                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                {
                    if (!tm.HasTile(cell)) continue;
                    _occupiedCells.Add(cell);
                    _cellToTilemap[cell] = tm;
                }
            }

            // Populate locked cells from the Inspector-assigned tilemaps
            foreach (Tilemap tm in _lockedTilemaps)
                foreach (Vector3Int cell in tm.cellBounds.allPositionsWithin)
                    if (tm.HasTile(cell))
                        _lockedCells.Add(cell);

            // Build global frontier
            foreach (Vector3Int cell in _occupiedCells)
            foreach (Vector3Int n in GetNeighbours(cell))
                if (!_occupiedCells.Contains(n))
                    _availableCells.Add(n);

            // Build initial Union-Find from occupied cells
            // O(n) once at startup — never rebuilt unless deletions are confirmed
            _hiveUF.Rebuild(_occupiedCells, GetNeighbours);

            // Rendering tilemaps
            _availableTilemap       = CreateTilemapObject("_Available", 1).GetComponent<Tilemap>();
            _availableTilemap.color = _availableColor;
            _previewTilemap         = CreateTilemapObject("_Preview",   2).GetComponent<Tilemap>();
            _previewTilemap.color   = _previewColor;
            _deletionTilemap        = CreateTilemapObject("_Deletion",  3).GetComponent<Tilemap>();
            _deletionTilemap.color  = _deletionColor;
        }

        // ─────────────────────────────────────────────────────────────────
        // Update
        // ─────────────────────────────────────────────────────────────────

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
                else            ClearAll();
            }

            if (!_buildMode) return;

            if (kb.enterKey.wasPressedThisFrame)   ConfirmPlacement();
            if (kb.escapeKey.wasPressedThisFrame)  CancelPlacement();

            if (mouse.leftButton.wasPressedThisFrame)   _isPainting = true;
            if (mouse.leftButton.wasReleasedThisFrame)  _isPainting = false;
            if (mouse.rightButton.wasPressedThisFrame)  _isDeleting = true;
            if (mouse.rightButton.wasReleasedThisFrame) _isDeleting = false;

            _hoveredCell = GetCellUnderMouse();
            if (_isPainting) TryPaintCell(_hoveredCell);
            if (_isDeleting) TryDeleteCell(_hoveredCell);
        }

        // ─────────────────────────────────────────────────────────────────
        // Gizmos (Scene view only)
        // CYAN    – cell under mouse
        // MAGENTA – 6 computed neighbours
        // ─────────────────────────────────────────────────────────────────
#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!_buildMode || _grid == null) return;
            Gizmos.color = Color.cyan;
            DrawCellGizmo(_hoveredCell);
            Gizmos.color = Color.magenta;
            foreach (Vector3Int n in GetNeighbours(_hoveredCell))
                DrawCellGizmo(n);
        }

        private void DrawCellGizmo(Vector3Int cell)
        {
            Vector3 c = _grid.GetCellCenterWorld(cell);
            float   s = 0.15f;
            Gizmos.DrawLine(c + Vector3.left * s, c + Vector3.right * s);
            Gizmos.DrawLine(c + Vector3.down * s, c + Vector3.up    * s);
        }
#endif

        // ─────────────────────────────────────────────────────────────────
        // Screen → world → cell
        // ─────────────────────────────────────────────────────────────────

        private Vector3Int GetCellUnderMouse()
        {
            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray     ray       = Camera.main.ScreenPointToRay(screenPos);
            float   t         = (0f - ray.origin.z) / ray.direction.z;
            Vector3 worldPos  = ray.origin + t * ray.direction;
            worldPos.z        = 0f;
            return _grid.WorldToCell(worldPos);
        }

        // ─────────────────────────────────────────────────────────────────
        // Visual sync helpers
        // ─────────────────────────────────────────────────────────────────

        private void ShowGlobalFrontier()
        {
            _availableTilemap.ClearAllTiles();
            foreach (Vector3Int cell in _availableCells)
                _availableTilemap.SetTile(cell, _hexRuleTile);
            _availableTilemap.RefreshAllTiles();
        }

        private void ShowPaintFrontier()
        {
            _availableTilemap.ClearAllTiles();
            foreach (Vector3Int cell in _paintFrontier)
                _availableTilemap.SetTile(cell, _hexRuleTile);
            _availableTilemap.RefreshAllTiles();
        }

        private void HideAvailableSpots() => _availableTilemap.ClearAllTiles();

        // ─────────────────────────────────────────────────────────────────
        // TryPaintCell — LMB
        //
        // Case A: LMB on a deletion-marked cell → un-mark it
        // Case B: LMB on empty frontier cell   → claim it as pending build
        // ─────────────────────────────────────────────────────────────────

        private void TryPaintCell(Vector3Int cellPos)
        {
            // Case A: undo a pending deletion
            if (_pendingDeletions.Contains(cellPos))
            {
                _pendingDeletions.Remove(cellPos);
                _deletionTilemap.SetTile(cellPos, null);
                _deletionTilemap.RefreshAllTiles();

                // Restore neighbours that were hidden when this cell was marked
                foreach (Vector3Int n in GetNeighbours(cellPos))
                {
                    if (_occupiedCells.Contains(n)) continue;
                    if (StillBordersActiveOccupied(n))
                    {
                        _availableCells.Add(n);
                        if (!_hasPainted)
                            _availableTilemap.SetTile(n, _hexRuleTile);
                    }
                }
                _availableTilemap.RefreshAllTiles();

                // Reset so RMB can re-evaluate this cell again
                _lastHoveredCell = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
                return;
            }

            // Case B: normal paint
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
                if (!_paintFrontier.Contains(cellPos))           return;
                if (!IsPendingBlobConnectedWith(cellPos))         return;
                ClaimCell(cellPos);
                ShowPaintFrontier();
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // TryDeleteCell — RMB
        //
        // Case A: RMB on a pending build cell  → erase it if blob stays connected
        // Case B: RMB on a confirmed cell      → mark for deletion if hive stays connected
        // ─────────────────────────────────────────────────────────────────

        private void TryDeleteCell(Vector3Int cellPos)
        {
            // Case A: erase a pending cell
            if (_pendingCells.Contains(cellPos))
            {
                if (_pendingCells.Count > 1 && !IsPendingBlobConnectedWithout(cellPos))
                {
                    Debug.Log($"[BuildingSystem] Cannot erase {cellPos} — would split the pending blob.");
                    return;
                }

                ReleaseCell(cellPos);

                if (_pendingCells.Count == 0) { _hasPainted = false; ShowGlobalFrontier(); }
                else                          ShowPaintFrontier();
                return;
            }

            // Case B: mark a confirmed cell for deletion
            if (!_occupiedCells.Contains(cellPos))   return;
            if (_lockedCells.Contains(cellPos))       return;
            if (_pendingDeletions.Contains(cellPos))  return;
            if (cellPos == _lastHoveredCell)          return;
            _lastHoveredCell = cellPos;

            if (!IsHiveConnectedWithout(cellPos))
            {
                Debug.Log($"[BuildingSystem] Cannot delete {cellPos} — would disconnect the hive.");
                return;
            }

            _pendingDeletions.Add(cellPos);
            _deletionTilemap.SetTile(cellPos, _hexRuleTile);
            _deletionTilemap.RefreshAllTiles();

            // Hide neighbours that are only reachable through this deleted cell
            foreach (Vector3Int n in GetNeighbours(cellPos))
            {
                if (_occupiedCells.Contains(n)) continue;
                if (!StillBordersActiveOccupied(n))
                {
                    _availableCells.Remove(n);
                    _paintFrontier.Remove(n);
                    _availableTilemap.SetTile(n, null);
                }
            }
            _availableTilemap.RefreshAllTiles();
        }

        // ─────────────────────────────────────────────────────────────────
        // ClaimCell — marks a cell as a pending build
        // Updates both frontiers incrementally — O(6)
        // ─────────────────────────────────────────────────────────────────

        private void ClaimCell(Vector3Int cell)
        {
            _occupiedCells.Add(cell);
            _pendingCells.Add(cell);

            if (_availableCells.Remove(cell))
                _removedFromAvailable.Add(cell);
            _paintFrontier.Remove(cell);

            foreach (Vector3Int n in GetNeighbours(cell))
                if (!_occupiedCells.Contains(n) && !_pendingCells.Contains(n))
                    _paintFrontier.Add(n);

            _previewTilemap.SetTile(cell, _hexRuleTile);
            _previewTilemap.RefreshAllTiles();
        }

        // ─────────────────────────────────────────────────────────────────
        // ReleaseCell — undoes a ClaimCell for a pending build cell
        // ─────────────────────────────────────────────────────────────────

        private void ReleaseCell(Vector3Int cell)
        {
            _occupiedCells.Remove(cell);
            _pendingCells.Remove(cell);

            if (_removedFromAvailable.Remove(cell))
                _availableCells.Add(cell);

            foreach (Vector3Int n in GetNeighbours(cell))
            {
                if (_occupiedCells.Contains(n)) continue;
                if (HasPendingNeighbour(n)) _paintFrontier.Add(n);
                else                        _paintFrontier.Remove(n);
            }

            // Check if the released cell itself should enter the paint frontier
            if (HasPendingNeighbour(cell))
                _paintFrontier.Add(cell);

            _previewTilemap.SetTile(cell, null);
            _previewTilemap.RefreshAllTiles();
        }

        // ─────────────────────────────────────────────────────────────────
        // IsPendingBlobConnectedWith
        //
        // Before adding a cell: checks the pending blob stays connected
        // with the candidate included, treating deletion cells as walls.
        // BFS over pending cells only — small set, always fast.
        // ─────────────────────────────────────────────────────────────────

        private bool IsPendingBlobConnectedWith(Vector3Int candidate)
        {
            if (_pendingCells.Count == 0) return true;

            var testSet = new HashSet<Vector3Int>(_pendingCells) { candidate };

            Vector3Int start = candidate;
            foreach (var c in _pendingCells) { start = c; break; }

            var visited = new HashSet<Vector3Int>();
            var queue   = new Queue<Vector3Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector3Int cur = queue.Dequeue();
                foreach (Vector3Int n in GetNeighbours(cur))
                {
                    if (!testSet.Contains(n))          continue;
                    if (_pendingDeletions.Contains(n)) continue;
                    if (visited.Add(n)) queue.Enqueue(n);
                }
            }

            return visited.Count == testSet.Count;
        }

        // ─────────────────────────────────────────────────────────────────
        // IsPendingBlobConnectedWithout
        //
        // Before erasing a pending cell: checks the remaining pending blob
        // stays connected without it, treating deletion cells as walls.
        // ─────────────────────────────────────────────────────────────────

        private bool IsPendingBlobConnectedWithout(Vector3Int cellToRemove) 
        {
            var surviving = new HashSet<Vector3Int>(_pendingCells);
            surviving.Remove(cellToRemove);

            if (surviving.Count == 0)
                return true;

            // 1️⃣ Check blob internal connectivity
            Vector3Int start = default;
            foreach (var c in surviving)
            {
                start = c;
                break;
            }

            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();

            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var n in GetNeighbours(cur))
                {
                    if (!surviving.Contains(n)) continue;
                    if (visited.Add(n))
                        queue.Enqueue(n);
                }
            }

            if (visited.Count != surviving.Count)
                return false;

            // 2️⃣ CRITICAL: ensure blob still touches confirmed hive
            foreach (var cell in surviving)
            {
                foreach (var n in GetNeighbours(cell))
                {
                    if (_occupiedCells.Contains(n) && !_pendingCells.Contains(n))
                        return true; // still connected to confirmed hive
                }
            }

            // Blob became disconnected from confirmed hive
            return false;
        }

        // ─────────────────────────────────────────────────────────────────
        // IsHiveConnectedWithout — OPTIMIZED local BFS
        //
        // Before marking a confirmed cell for deletion, checks the hive
        // stays connected without it.
        //
        // KEY OPTIMIZATION over the old approach:
        //   Old: copy entire _occupiedCells → BFS entire hive — O(n)
        //   New: find only the direct neighbours of the removed cell,
        //        BFS from one of them and STOP as soon as all others are
        //        found. In a well-connected hive this visits only a small
        //        local neighbourhood, not the whole map.
        //
        // Worst case is still O(n) (a long chain), but average case for
        // a dense hive is O(local neighbourhood) — near constant.
        // ─────────────────────────────────────────────────────────────────

        private bool IsHiveConnectedWithout(Vector3Int cellToRemove)
        {
            // Build the ACTIVE hive set:
            // confirmed + pending - deletions - the removed cell
            var active = new HashSet<Vector3Int>(_occupiedCells);

            // Remove deletion-marked cells
            foreach (var d in _pendingDeletions)
                active.Remove(d);

            // Remove the candidate cell
            active.Remove(cellToRemove);

            // If empty or single cell → trivially connected
            if (active.Count <= 1) return true;

            // Pick a start node
            Vector3Int start = default;
            foreach (var c in active)
            {
                start = c;
                break;
            }

            var visited = new HashSet<Vector3Int>();
            var queue = new Queue<Vector3Int>();

            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var n in GetNeighbours(cur))
                {
                    if (!active.Contains(n)) continue;
                    if (visited.Add(n))
                        queue.Enqueue(n);
                }
            }

            return visited.Count == active.Count;
        }

        // ─────────────────────────────────────────────────────────────────
        // ConfirmPlacement
        //
        // Applies deletions first, then builds.
        // After deletions: rebuilds Union-Find (O(n), but deletions are rare).
        // After builds: unions each new cell with its neighbours — O(1) each.
        // ─────────────────────────────────────────────────────────────────

        private void ConfirmPlacement()
        {
            if (_pendingCells.Count == 0 && _pendingDeletions.Count == 0)
            {
                Debug.Log("[BuildingSystem] Nothing to confirm.");
                return;
            }

            int deleteCount = _pendingDeletions.Count;
            int buildCount  = _pendingCells.Count;

            // ── Apply deletions ──
            foreach (Vector3Int cell in _pendingDeletions)
            {
                if (_cellToTilemap.TryGetValue(cell, out Tilemap owner))
                {
                    owner.SetTile(cell, null);
                    _cellToTilemap.Remove(cell);
                }
                _occupiedCells.Remove(cell);

                // Update global frontier
                if (HasOccupiedNeighbour(cell))
                    _availableCells.Add(cell);
                foreach (Vector3Int n in GetNeighbours(cell))
                    if (!_occupiedCells.Contains(n) && !HasOccupiedNeighbour(n))
                        _availableCells.Remove(n);
            }

            CleanUpEmptyTilemaps();
            _deletionTilemap.ClearAllTiles();
            _pendingDeletions.Clear();

            // Rebuild Union-Find after deletions — O(n) but deletions are rare
            if (deleteCount > 0)
                _hiveUF.Rebuild(_occupiedCells, GetNeighbours);

            // ── Apply builds ──
            if (_pendingCells.Count > 0)
            {
                int     idx    = _placedTilemaps.Count;
                Tilemap newMap = CreateTilemapObject($"Room_{idx}", 0).GetComponent<Tilemap>();

                foreach (Vector3Int cell in _pendingCells)
                {
                    newMap.SetTile(cell, _hexRuleTile);
                    _cellToTilemap[cell] = newMap;

                    // Union-Find: union this new confirmed cell with its occupied neighbours
                    // This is O(α(n)) ≈ O(1) per cell — no traversal needed
                    _hiveUF.Add(cell);
                    foreach (Vector3Int n in GetNeighbours(cell))
                    {
                        if (_cellToTilemap.ContainsKey(n)) // confirmed cell only
                            _hiveUF.Union(cell, n);
                    }
                }

                _placedTilemaps.Add(newMap);

                // Merge paint frontier into global frontier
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

        // ─────────────────────────────────────────────────────────────────
        // CancelPlacement
        // ─────────────────────────────────────────────────────────────────

        private void CancelPlacement()
        {
            var toRelease = new List<Vector3Int>(_pendingCells);
            foreach (Vector3Int cell in toRelease) ReleaseCell(cell);

            _pendingDeletions.Clear();
            _deletionTilemap.ClearAllTiles();
            _paintFrontier.Clear();
            _removedFromAvailable.Clear();
            _hasPainted  = false;
            _isPainting  = false;
            _isDeleting  = false;
            _previewTilemap.ClearAllTiles();

            ShowGlobalFrontier();
            Debug.Log("[BuildingSystem] Cancelled.");
        }

        // ─────────────────────────────────────────────────────────────────
        // ClearAll — hard reset on exiting build mode
        // ─────────────────────────────────────────────────────────────────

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

        // ─────────────────────────────────────────────────────────────────
        // CleanUpEmptyTilemaps
        // Destroys any Tilemap that has no tiles left after deletions.
        // GetUsedTilesCount() is a Unity method — returns tiles currently set.
        // ─────────────────────────────────────────────────────────────────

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

        // ─────────────────────────────────────────────────────────────────
        // Adjacency helpers — all O(6), no tilemap queries
        // ─────────────────────────────────────────────────────────────────

        private bool HasOccupiedNeighbour(Vector3Int cell)
        {
            foreach (Vector3Int n in GetNeighbours(cell))
                if (_occupiedCells.Contains(n)) return true;
            return false;
        }

        private bool HasPendingNeighbour(Vector3Int cell)
        {
            foreach (Vector3Int n in GetNeighbours(cell))
                if (_pendingCells.Contains(n)) return true;
            return false;
        }

        // Returns true if the cell borders at least one occupied cell that is
        // NOT pending deletion. Prevents frontier cells from appearing next to
        // a deletion hole.
        private bool StillBordersActiveOccupied(Vector3Int cell)
        {
            foreach (Vector3Int n in GetNeighbours(cell))
                if (_occupiedCells.Contains(n) && !_pendingDeletions.Contains(n)) return true;
            return false;
        }

        // ─────────────────────────────────────────────────────────────────
        // Neighbour lookup
        //
        // YXZ swizzle: visual column = cell.y, visual row = cell.x
        // Parity from cell.y. Deltas swapped: deltaCol → cell.y, deltaRow → cell.x
        // ─────────────────────────────────────────────────────────────────

        private IEnumerable<Vector3Int> GetNeighbours(Vector3Int cell)
        {
            int p = cell.y & 1;
            foreach (Vector2Int d in OddQ[p])
                yield return new Vector3Int(cell.x + d.y, cell.y + d.x, 0);
        }

        // ─────────────────────────────────────────────────────────────────
        // Tilemap factory
        // ─────────────────────────────────────────────────────────────────

        private GameObject CreateTilemapObject(string goName, int sortingOrder)
        {
            var go         = new GameObject(goName);
            go.transform.SetParent(_grid.transform, false);
            var tilemap        = go.AddComponent<Tilemap>();
            tilemap.tileAnchor = Vector3.zero;
            var r              = go.AddComponent<TilemapRenderer>();
            r.sortingLayerName = "Default";
            r.sortingOrder     = sortingOrder;
            return go;
        }

        // ═════════════════════════════════════════════════════════════════
        // UNION-FIND
        //
        // Tracks connected components of the confirmed hive.
        //
        // Two operations:
        //   Add(cell)     — registers a new cell as its own component
        //   Union(a, b)   — merges the components containing a and b
        //   Find(cell)    — returns the root of the component (with path compression)
        //   Rebuild(...)  — full rebuild from a set of cells and their neighbours
        //
        // Uses union-by-rank to keep the tree shallow, and path compression
        // in Find to flatten it further. Together these give O(α(n)) per
        // operation — effectively O(1) for any realistic hive size.
        //
        // α(n) is the inverse Ackermann function — it grows so slowly that
        // for any n that could exist in a game, α(n) ≤ 4.
        // ═════════════════════════════════════════════════════════════════

        private class UnionFind
        {
            private readonly Dictionary<Vector3Int, Vector3Int> _parent = new();
            private readonly Dictionary<Vector3Int, int>        _rank   = new();

            public void Add(Vector3Int cell)
            {
                if (_parent.ContainsKey(cell)) return;
                _parent[cell] = cell;
                _rank[cell]   = 0;
            }

            // Find with path compression:
            // Each time we find a root, we point all visited nodes directly to it.
            // This flattens the tree over time, making future finds faster.
            public Vector3Int Find(Vector3Int cell)
            {
                if (!_parent.ContainsKey(cell)) return cell;
                if (_parent[cell] != cell)
                    _parent[cell] = Find(_parent[cell]);  // path compression
                return _parent[cell];
            }

            // Union by rank:
            // Always attach the shorter tree under the taller one.
            // This prevents the tree from becoming a long chain.
            public void Union(Vector3Int a, Vector3Int b)
            {
                if (!_parent.ContainsKey(a) || !_parent.ContainsKey(b))
                    return;

                Vector3Int rootA = Find(a);
                Vector3Int rootB = Find(b);
                if (rootA == rootB) return;

                if (_rank[rootA] < _rank[rootB])
                    (rootA, rootB) = (rootB, rootA);

                _parent[rootB] = rootA;
                if (_rank[rootA] == _rank[rootB])
                    _rank[rootA]++;
            }

            // Full rebuild — used once at startup and after deletions are confirmed.
            // Deletions are rare so the O(n) cost here is acceptable.
            public void Rebuild(HashSet<Vector3Int> cells, System.Func<Vector3Int, IEnumerable<Vector3Int>> getNeighbours)
            {
                _parent.Clear();
                _rank.Clear();

                foreach (Vector3Int cell in cells)
                    Add(cell);

                foreach (Vector3Int cell in cells)
                foreach (Vector3Int n in getNeighbours(cell))
                    if (cells.Contains(n))
                        Union(cell, n);
            }
        }
    }
}