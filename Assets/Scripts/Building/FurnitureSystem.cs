using System.Collections.Generic;
using Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Building
{
    /// <summary>
    /// Manages furniture placement on a sub-grid overlaid on the room grid.
    ///
    /// Controls — bound in the Furniture action map (toggled from Game map):
    ///   F (Game)  - toggle furniture mode (blocked while build mode is active)
    ///   Q / E     - cycle furniture types
    ///   R         - rotate 60 degrees CW (if piece allows)
    ///   M         - mirror horizontally (if piece allows)
    ///   LMB       - place furniture
    ///   Escape    - exit furniture mode
    ///
    /// Dependencies: HexGrid, MouseInput, TilemapFactory, BuildingSystem, InputManager
    /// </summary>
    public class FurnitureSystem : MonoBehaviour
    {
        // ─── Inspector ─────────────────────────────────────────────────────

        [Header("References")]
        [SerializeField] private Grid subGrid;
        [SerializeField] private Grid roomGrid;
        [SerializeField] private TileBase previewTile;

        [Header("Furniture Types")]
        [SerializeField] private List<FurnitureDefinition> furnitureTypes = new();

        [Header("Colors")]
        [SerializeField] private Color validColor   = new Color(0f, 1f, 0f, 0.5f);
        [SerializeField] private Color invalidColor = new Color(1f, 0f, 0f, 0.5f);

        // ─── Private state ─────────────────────────────────────────────────

        private BuildingSystem _buildingSystem;

        private Tilemap _validTilemap;
        private Tilemap _invalidTilemap;

        private readonly HashSet<Vector3Int>  _occupiedSubCells = new();
        private readonly List<PlacedFurniture> _placedFurniture = new();

        private GameObject    _furnitureContainer;
        private GameObject    _spritePreviewGo;
        private SpriteRenderer _spritePreviewSr;

        private bool       _furnitureMode;
        private int        _selectedIndex;
        private int        _rotation;   // 0–5, each step = 60 degrees CW
        private bool       _mirrored;
        private Vector3Int _hoveredSubCell;

        private FurnitureDefinition CurrentDef =>
            furnitureTypes.Count > 0 ? furnitureTypes[_selectedIndex] : null;

        // ─── Cached action references ──────────────────────────────────────

        private PlayerInputActions.GameActions      _gameInput;
        private PlayerInputActions.FurnitureActions _furnitureInput;

        // ─── Lifecycle ─────────────────────────────────────────────────────

        private void Start()
        {
            _buildingSystem = FindFirstObjectByType<BuildingSystem>();

            _validTilemap       = TilemapFactory.Create(subGrid.transform, "_FurnitureValid",   5);
            _validTilemap.color = validColor;
            _invalidTilemap       = TilemapFactory.Create(subGrid.transform, "_FurnitureInvalid", 6);
            _invalidTilemap.color = invalidColor;

            _furnitureContainer = new GameObject("_PlacedFurniture");

            _spritePreviewGo = new GameObject("_FurniturePreviewSprite");
            _spritePreviewSr = _spritePreviewGo.AddComponent<SpriteRenderer>();
            _spritePreviewSr.sortingOrder = 15;
            _spritePreviewGo.SetActive(false);
        }

        private void OnEnable()
        {
            _gameInput      = InputManager.Instance.Game;
            _furnitureInput = InputManager.Instance.Furniture;

            _gameInput.ToggleFurnitureMode.performed    += OnToggleFurnitureMode;
            _furnitureInput.ToggleFurnitureMode.performed += OnToggleFurnitureMode; // also fires when Furniture map is active
            _furnitureInput.Place.performed               += OnPlace;
            _furnitureInput.CycleNext.performed      += OnCycleNext;
            _furnitureInput.CyclePrev.performed      += OnCyclePrev;
            _furnitureInput.Rotate.performed         += OnRotate;
            _furnitureInput.Mirror.performed         += OnMirror;
            _furnitureInput.Exit.performed           += OnExit;
        }

        private void OnDisable()
        {
            _gameInput.ToggleFurnitureMode.performed    -= OnToggleFurnitureMode;
            _furnitureInput.ToggleFurnitureMode.performed -= OnToggleFurnitureMode;
            _furnitureInput.Place.performed               -= OnPlace;
            _furnitureInput.CycleNext.performed      -= OnCycleNext;
            _furnitureInput.CyclePrev.performed      -= OnCyclePrev;
            _furnitureInput.Rotate.performed         -= OnRotate;
            _furnitureInput.Mirror.performed         -= OnMirror;
            _furnitureInput.Exit.performed           -= OnExit;
        }

        // ─── Input callbacks ───────────────────────────────────────────────

        private void OnToggleFurnitureMode(InputAction.CallbackContext ctx)
        {
            if (_buildingSystem != null && _buildingSystem.IsBuildMode) return;
            if (_furnitureMode) ExitFurnitureMode();
            else EnterFurnitureMode();
        }

        private void OnPlace(InputAction.CallbackContext ctx)     => TryPlace();
        private void OnCycleNext(InputAction.CallbackContext ctx) => CycleSelected(+1);
        private void OnCyclePrev(InputAction.CallbackContext ctx) => CycleSelected(-1);

        private void OnRotate(InputAction.CallbackContext ctx)
        {
            if (CurrentDef == null || !CurrentDef.canRotate) return;
            _rotation = (_rotation + 1) % 6;
            UpdatePreview();
        }

        private void OnMirror(InputAction.CallbackContext ctx)
        {
            if (CurrentDef == null || !CurrentDef.canMirror) return;
            _mirrored = !_mirrored;
            UpdatePreview();
        }

        private void OnExit(InputAction.CallbackContext ctx) => ExitFurnitureMode();

        // ─── Update — cursor tracking only ────────────────────────────────

        private void Update()
        {
            if (!_furnitureMode) return;

            // Auto-exit if build mode activates
            if (_buildingSystem != null && _buildingSystem.IsBuildMode)
            {
                ExitFurnitureMode();
                return;
            }

            Vector2    screenPos   = _furnitureInput.CursorPosition.ReadValue<Vector2>();
            Vector3Int newHovered  = MouseInput.GetCell(subGrid, screenPos);

            if (newHovered != _hoveredSubCell)
            {
                _hoveredSubCell = newHovered;
                UpdatePreview();
            }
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
            go.transform.SetParent(_furnitureContainer.transform, false);
            go.transform.position   = worldPos;
            go.transform.rotation   = Quaternion.Euler(0f, 0f, -_rotation * 60f);
            go.transform.localScale = new Vector3(_mirrored ? -1f : 1f, 1f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite       = CurrentDef.sprite;
            sr.sortingOrder = 10;

            _placedFurniture.Add(new PlacedFurniture
            {
                Definition = CurrentDef,
                Cells      = cells,
                Instance   = go,
            });

            UpdatePreview();
            Debug.Log($"[FurnitureSystem] Placed {CurrentDef.furnitureName} at {_hoveredSubCell}");
        }

        // ─── Footprint ────────────────────────────────────────────────────

        private List<Vector3Int> GetFootprintSubCells(Vector3Int pivot)
        {
            var result = new List<Vector3Int>();
            if (CurrentDef == null) return result;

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
            Tilemap requiredRoom = null;

            foreach (Vector3Int cell in cells)
            {
                if (_occupiedSubCells.Contains(cell)) return false;

                Tilemap room = GetRoomForSubCell(cell);
                if (room == null) return false;

                if (requiredRoom == null) requiredRoom = room;
                else if (room != requiredRoom) return false;
            }
            return true;
        }

        /// <summary>
        /// Returns which room (Tilemap) this sub-cell sits fully inside,
        /// or null if any sample point is outside a room or in a different room.
        /// Samples center + 6 corners — all 7 must map to the same room.
        /// </summary>
        private Tilemap GetRoomForSubCell(Vector3Int subCell)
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

            Tilemap room = null;
            foreach (Vector3 point in samplePoints)
            {
                Vector3 p = point; p.z = 0f;
                Vector3Int roomCell = roomGrid.WorldToCell(p);
                Tilemap cellRoom = _buildingSystem?.GetCellRoom(roomCell);

                if (cellRoom == null) return null;
                if (room == null) room = cellRoom;
                else if (cellRoom != room) return null;
            }

            return room;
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

            var  cells  = GetFootprintSubCells(_hoveredSubCell);
            bool valid  = IsPlacementValid(cells);

            Tilemap target = valid ? _validTilemap : _invalidTilemap;
            foreach (Vector3Int cell in cells)
                target.SetTile(cell, previewTile);

            _validTilemap.RefreshAllTiles();
            _invalidTilemap.RefreshAllTiles();

            if (CurrentDef.sprite != null)
            {
                _spritePreviewGo.SetActive(true);
                _spritePreviewGo.transform.position   = subGrid.GetCellCenterWorld(_hoveredSubCell);
                _spritePreviewGo.transform.rotation   = Quaternion.Euler(0f, 0f, -_rotation * 60f);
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
            _furnitureMode  = true;
            _rotation       = 0;
            _mirrored       = false;

            Vector2 screenPos = _furnitureInput.CursorPosition.ReadValue<Vector2>();
            _hoveredSubCell   = MouseInput.GetCell(subGrid, screenPos);

            InputManager.Instance.SwitchContext(InputContext.Furniture);
            UpdatePreview();
            Debug.Log("[FurnitureSystem] Furniture mode ON");
        }

        private void ExitFurnitureMode()
        {
            _furnitureMode = false;
            _validTilemap.ClearAllTiles();
            _invalidTilemap.ClearAllTiles();
            _spritePreviewGo.SetActive(false);

            InputManager.Instance.SwitchContext(InputContext.Game);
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
                Gizmos.color = GetRoomForSubCell(cell) != null ? Color.green : Color.red;
                Gizmos.DrawSphere(worldCenter, 0.04f);
            }
        }
#endif

        // ─── Data ─────────────────────────────────────────────────────────

        private class PlacedFurniture
        {
            public FurnitureDefinition Definition;
            public List<Vector3Int>    Cells;
            public GameObject          Instance;
        }
    }
}