using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    /// <summary>
    /// Manages furniture placement on a sub-grid overlaid on the room grid.
    ///
    /// Scene setup:
    ///   - Sub-grid: sibling Grid with scale 0.25, flat-top hex, YXZ swizzle,
    ///     same position as the room Grid. Assign to _subGrid.
    ///   - Room Grid: assign to _roomGrid.
    ///   - A plain hex Tile asset for footprint preview: assign to _previewTile.
    ///
    /// Controls (Furniture Mode only):
    ///   F       - toggle furniture mode (blocked while build mode is active)
    ///   Q / E   - cycle furniture types
    ///   R       - rotate 60 degrees CW (if piece allows)
    ///   M       - mirror horizontally (if piece allows)
    ///   LMB     - place furniture
    ///   Escape  - exit furniture mode
    ///
    /// Dependencies: HexGrid, MouseInput, TilemapFactory, BuildingSystem
    /// </summary>
    public class FurnitureSystem : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Grid subGrid;
        [SerializeField] private Grid roomGrid;
        [SerializeField] private TileBase previewTile;

        [Header("Furniture Types")]
        [SerializeField] private List<FurnitureDefinition> furnitureTypes = new();

        [Header("Colors")]
        [SerializeField] private Color validColor   = new Color(0f, 1f, 0f, 0.5f);
        [SerializeField] private Color invalidColor = new Color(1f, 0f, 0f, 0.5f);

        private BuildingSystem _buildingSystem;

        private Tilemap _validTilemap;
        private Tilemap _invalidTilemap;

        private readonly HashSet<Vector3Int> _occupiedSubCells = new();
        private readonly List<PlacedFurniture> _placedFurniture = new();

        // Hover preview sprite — follows the mouse pivot in furniture mode
        private GameObject _spritePreviewGo;
        private SpriteRenderer _spritePreviewSr;

        private bool _furnitureMode;
        private int _selectedIndex;
        private int _rotation; // 0-5, each step = 60 degrees CW
        private bool _mirrored;
        private Vector3Int _hoveredSubCell;

        private FurnitureDefinition CurrentDef =>
            furnitureTypes.Count > 0 ? furnitureTypes[_selectedIndex] : null;

        private void Start()
        {
            _buildingSystem = FindFirstObjectByType<BuildingSystem>();

            _validTilemap = TilemapFactory.Create(subGrid.transform, "_FurnitureValid", 5);
            _validTilemap.color = validColor;
            _invalidTilemap = TilemapFactory.Create(subGrid.transform, "_FurnitureInvalid", 6);
            _invalidTilemap.color = invalidColor;

            _spritePreviewGo = new GameObject("_FurniturePreviewSprite");
            _spritePreviewSr = _spritePreviewGo.AddComponent<SpriteRenderer>();
            _spritePreviewSr.sortingOrder = 15;
            _spritePreviewGo.SetActive(false);
        }

        private void Update()
        {
            if (_buildingSystem != null && _buildingSystem.IsBuildMode && _furnitureMode)
                ExitFurnitureMode();

            var kb    = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (kb.fKey.wasPressedThisFrame)
            {
                if (_buildingSystem != null && _buildingSystem.IsBuildMode) return;
                if (_furnitureMode) ExitFurnitureMode();
                else EnterFurnitureMode();
            }

            if (!_furnitureMode) return;

            if (kb.escapeKey.wasPressedThisFrame) { ExitFurnitureMode(); return; }

            if (kb.eKey.wasPressedThisFrame) CycleSelected(+1);
            if (kb.qKey.wasPressedThisFrame) CycleSelected(-1);

            if (kb.rKey.wasPressedThisFrame && CurrentDef != null && CurrentDef.canRotate)
            {
                _rotation = (_rotation + 1) % 6;
                UpdatePreview();
            }

            if (kb.mKey.wasPressedThisFrame && CurrentDef != null && CurrentDef.canMirror)
            {
                _mirrored = !_mirrored;
                UpdatePreview();
            }

            Vector3Int newHovered = MouseInput.GetCell(subGrid);
            if (newHovered != _hoveredSubCell)
            {
                _hoveredSubCell = newHovered;
                UpdatePreview();
            }

            if (mouse.leftButton.wasPressedThisFrame)
                TryPlace();
        }

        // ─── Placement ────────────────────────────────────────────────────

        private void TryPlace()
        {
            if (CurrentDef == null) return;

            var cells = GetFootprintSubCells(_hoveredSubCell);
            if (!IsPlacementValid(cells)) return;

            foreach (Vector3Int cell in cells)
                _occupiedSubCells.Add(cell);

            Vector3 worldPos = subGrid.GetCellCenterWorld(_hoveredSubCell);
            var go = new GameObject(CurrentDef.furnitureName);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(0f, 0f, -_rotation * 60f);
            go.transform.localScale = new Vector3(_mirrored ? -1f : 1f, 1f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = CurrentDef.sprite;
            sr.sortingOrder = 10;

            _placedFurniture.Add(new PlacedFurniture
            {
                Definition = CurrentDef,
                Cells = cells,
                Instance = go,
            });

            UpdatePreview();
            Debug.Log($"[FurnitureSystem] Placed {CurrentDef.furnitureName} at {_hoveredSubCell}");
        }

        // ─── Footprint ────────────────────────────────────────────────────

        private List<Vector3Int> GetFootprintSubCells(Vector3Int pivot)
        {
            var result = new List<Vector3Int>();
            if (CurrentDef == null) return result;

            // Convert to axial so offset addition is linear (offset coords are parity-dependent)
            (int pq, int pr) = HexGrid.ToAxial(pivot);

            foreach (Vector2Int offset in CurrentDef.footprint)
            {
                (int dq, int dr) = HexGrid.TransformOffset(offset.x, offset.y, _rotation, _mirrored);
                result.Add(HexGrid.FromAxial(pq + dq, pr + dr));
            }

            return result;
        }

        // ─── Validity ─────────────────────────────────────────────────────

        private bool IsPlacementValid(List<Vector3Int> cells)
        {
            foreach (Vector3Int cell in cells)
            {
                if (_occupiedSubCells.Contains(cell)) return false;
                if (!IsSubCellInsideRoom(cell)) return false;
            }
            return true;
        }

        /// <summary>
        /// Full-overlap check: samples center + 6 corners of the sub-cell.
        /// All 7 points must land inside an occupied room cell.
        /// cellSize is unscaled so we multiply by lossyScale for true world radius.
        /// </summary>
        private bool IsSubCellInsideRoom(Vector3Int subCell)
        {
            Vector3 center = subGrid.GetCellCenterWorld(subCell);
            center.z = 0f;

            float r = subGrid.cellSize.x * subGrid.transform.lossyScale.x * 0.45f;

            Vector3[] samplePoints =
            {
                center,
                center + new Vector3( r,          0,           0),
                center + new Vector3(-r,          0,           0),
                center + new Vector3( r * 0.5f,   r * 0.866f, 0),
                center + new Vector3(-r * 0.5f,   r * 0.866f, 0),
                center + new Vector3( r * 0.5f,  -r * 0.866f, 0),
                center + new Vector3(-r * 0.5f,  -r * 0.866f, 0),
            };

            foreach (Vector3 point in samplePoints)
            {
                Vector3 p = point;
                p.z = 0f;
                Vector3Int roomCell = roomGrid.WorldToCell(p);
                if (_buildingSystem == null || !_buildingSystem.OccupiedCells.Contains(roomCell))
                    return false;
            }

            return true;
        }

        // ─── Preview ──────────────────────────────────────────────────────

        private void UpdatePreview()
        {
            _validTilemap.ClearAllTiles();
            _invalidTilemap.ClearAllTiles();

            if (CurrentDef == null)
            {
                _spritePreviewGo.SetActive(false);
                return;
            }

            var cells = GetFootprintSubCells(_hoveredSubCell);
            bool valid = IsPlacementValid(cells);

            Tilemap target = valid ? _validTilemap : _invalidTilemap;
            foreach (Vector3Int cell in cells)
                target.SetTile(cell, previewTile);

            _validTilemap.RefreshAllTiles();
            _invalidTilemap.RefreshAllTiles();

            if (CurrentDef.sprite != null)
            {
                _spritePreviewGo.SetActive(true);
                _spritePreviewGo.transform.position = subGrid.GetCellCenterWorld(_hoveredSubCell);
                _spritePreviewGo.transform.rotation = Quaternion.Euler(0f, 0f, -_rotation * 60f);
                _spritePreviewGo.transform.localScale = new Vector3(_mirrored ? -1f : 1f, 1f, 1f);
                _spritePreviewSr.sprite = CurrentDef.sprite;
                _spritePreviewSr.color  = valid
                    ? new Color(validColor.r,   validColor.g,   validColor.b,   0.75f)
                    : new Color(invalidColor.r, invalidColor.g, invalidColor.b, 0.75f);
            }
            else
            {
                _spritePreviewGo.SetActive(false);
            }
        }

        // ─── Mode management ──────────────────────────────────────────────

        private void EnterFurnitureMode()
        {
            _furnitureMode = true;
            _rotation = 0;
            _mirrored = false;
            _hoveredSubCell = MouseInput.GetCell(subGrid);
            UpdatePreview();
            Debug.Log("[FurnitureSystem] Furniture mode ON");
        }

        private void ExitFurnitureMode()
        {
            _furnitureMode = false;
            _validTilemap.ClearAllTiles();
            _invalidTilemap.ClearAllTiles();
            _spritePreviewGo.SetActive(false);
            Debug.Log("[FurnitureSystem] Furniture mode OFF");
        }

        private void CycleSelected(int dir)
        {
            if (furnitureTypes.Count == 0) return;
            _selectedIndex = (_selectedIndex + dir + furnitureTypes.Count) % furnitureTypes.Count;
            _rotation = 0;
            _mirrored = false;
            UpdatePreview();
            Debug.Log($"[FurnitureSystem] Selected: {CurrentDef?.furnitureName}");
        }

        // ─── Debug ────────────────────────────────────────────────────────
#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!_furnitureMode || CurrentDef == null) return;

            foreach (Vector3Int cell in GetFootprintSubCells(_hoveredSubCell))
            {
                Vector3 worldCenter = subGrid.GetCellCenterWorld(cell);
                worldCenter.z = 0f;
                Gizmos.color = IsSubCellInsideRoom(cell) ? Color.green : Color.red;
                Gizmos.DrawSphere(worldCenter, 0.04f);
            }
        }
#endif

        // ─── Data ─────────────────────────────────────────────────────────

        private class PlacedFurniture
        {
            public FurnitureDefinition Definition;
            public List<Vector3Int> Cells;
            public GameObject Instance;
        }
    }
}