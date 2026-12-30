using System.Collections.Generic;
using System.Linq;
using EditSystem.CellEditMode;
using Input;
using MouseInputs;
using SaveAndLoad;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeManager : NetworkBehaviour, IEditModeManager
    {
        // --- References ----------------------------------------------------------------------------------------------

        [Header("References")] [SerializeField]
        private Grid subGrid;

        [SerializeField] private Grid roomGrid;
        [SerializeField] private TileBase previewTile;

        [Space] [SerializeField] private Tilemap validTilemap;

        [SerializeField] private Tilemap invalidTilemap;

        [Space] [SerializeField] private Furniture furniturePrefab;

        [SerializeField] private Transform furnitureParent;

        [Space] [SerializeField] private FurniturePreview furniturePreview;

        [Header("Colors")] [SerializeField] private Color validColor = new(0f, 1f, 0f, 0.5f);

        [SerializeField] private Color invalidColor = new(1f, 0f, 0f, 0.5f);

        [HideInInspector] public FurnitureDefinitionScrObj selectedFurniture;
        private bool _mirrored;

        // --- Private variables ---------------------------------------------------------------------------------------

        private int _rotation; // 0–5, each step = 60 degrees CW
        public static FurnitureEditModeManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        #region Rotate Furniture

        public void OnRotate(Vector3Int hoveredCell)
        {
            if (selectedFurniture == null || !selectedFurniture.canRotate) return;
            _rotation = (_rotation + 1) % 6;
            UpdatePreview(hoveredCell);
        }

        #endregion

        #region Mirror Furniture

        public void OnMirror(Vector3Int hoveredCell)
        {
            if (selectedFurniture == null || !selectedFurniture.canMirror) return;
            _mirrored = !_mirrored;
            UpdatePreview(hoveredCell);
        }

        #endregion

        #region Preview

        public void UpdatePreview(Vector3Int hoveredCell)
        {
            validTilemap.ClearAllTiles();
            invalidTilemap.ClearAllTiles();

            if (selectedFurniture == null)
            {
                furniturePreview.gameObject.SetActive(false);
                return;
            }

            var cells = GetFootprintSubCells(selectedFurniture.id, hoveredCell, _rotation, _mirrored);
            var valid = IsPlacementValid(cells);

            var target = valid ? validTilemap : invalidTilemap;
            foreach (var cell in cells) target.SetTile(cell, previewTile);

            validTilemap.RefreshAllTiles();
            invalidTilemap.RefreshAllTiles();

            if (selectedFurniture.sprite != null)
            {
                furniturePreview.gameObject.SetActive(true);

                furniturePreview.UpdateRendering(
                    subGrid.GetCellCenterWorld(hoveredCell),
                    _rotation,
                    _mirrored,
                    selectedFurniture.sprite,
                    selectedFurniture.buffRange,
                    valid
                        ? new Color(validColor.r, validColor.g, validColor.b, 0.75f)
                        : new Color(invalidColor.r, invalidColor.g, invalidColor.b, 0.75f));
            }
            else
            {
                furniturePreview.gameObject.SetActive(false);
            }
        }

        #endregion

        #region Place Furniture

        public void TryPlace(Vector3Int subGridHoveredCell)
        {
            if (selectedFurniture == null) return;

            // I need to use the cell's grid (not the furniture's one)
            var roomGridHoveredCell = MouseInput.GetCell(roomGrid, Mouse.current.position.value);
            var ownerId = CellEditModeManager.Instance.GetCellOwner(roomGridHoveredCell);

            TryPlaceServerRpc(selectedFurniture.id, subGridHoveredCell, roomGridHoveredCell, _rotation, _mirrored,
                ownerId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TryPlaceServerRpc(string furnitureId, Vector3Int subGridHoveredCell,
            Vector3Int roomGridHoveredCell, int rotation, bool isMirrored, ulong ownerId)
        {
            var cells = GetFootprintSubCells(furnitureId, subGridHoveredCell, rotation, isMirrored);
            if (!IsPlacementValid(cells)) return;

            PlaceClientRpc(furnitureId, subGridHoveredCell, roomGridHoveredCell, rotation, isMirrored, ownerId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlaceClientRpc(string furnitureId, Vector3Int subGridHoveredCell, Vector3Int roomGridHoveredCell,
            int rotation, bool isMirrored, ulong ownerId)
        {
            var furnitureDef = FurnitureRegistry.Instance.Get(furnitureId);

            if (furnitureDef == null) return;

            var cells = GetFootprintSubCells(furnitureId, subGridHoveredCell, rotation, isMirrored);

            foreach (var cell in cells)
                SubGridManager.OccupiedSubCells.Add(cell);

            var worldPos = subGrid.GetCellCenterWorld(subGridHoveredCell);
            var newFurniture = Instantiate(furniturePrefab, furnitureParent);

            newFurniture.Init(
                furnitureDef,
                worldPos,
                rotation,
                isMirrored,
                furnitureDef.sprite);

            if (HiveRegistry.TryGet(ownerId, out var entry))
            {
                var pivotCellPosition = HexGrid.AxialToOddQ(
                    HexGrid.OddQToAxial(new Vector2Int(subGridHoveredCell.x, subGridHoveredCell.y)) -
                    entry.AxialOffset * 4); // subGrid scale

                var parentRoomCell = HexGrid.AxialToOddQ(
                    HexGrid.OddQToAxial(new Vector2Int(roomGridHoveredCell.x, roomGridHoveredCell.y)) -
                    entry.AxialOffset);

                entry.HiveData.AddFurniture(new FurnitureData
                {
                    id = furnitureId,
                    pivotCellPosition = pivotCellPosition,
                    rotationAngle = rotation,
                    isMirrored = isMirrored
                }, parentRoomCell);

                if (NetworkManager.LocalClientId == ownerId)
                {
                    GameManager.Instance.currentGameData.hiveData = entry.HiveData;

                    SaveAndLoadSystem.Service.SaveGameData(GameManager.Instance.currentGameData);
                }
            }

            UpdatePreview(subGridHoveredCell);
        }

        #endregion

        #region Helpers

        public List<Vector3Int> GetFootprintSubCells(string furnitureId, Vector3Int pivot, int rotation,
            bool isMirrored)
        {
            var result = new List<Vector3Int>();
            var furnitureDef = FurnitureRegistry.Instance.Get(furnitureId);

            if (furnitureDef == null) return result;

            var axialPivot = HexGrid.OddQToAxial((Vector2Int)pivot);

            foreach (var offset in furnitureDef.footprint)
            {
                var (dq, dr) = HexGrid.TransformOffset(offset.x, offset.y, rotation, isMirrored);
                result.Add((Vector3Int)HexGrid.AxialToOddQ(new Vector2Int(axialPivot.x + dq, axialPivot.y + dr)));
            }

            return result;
        }

        private bool IsPlacementValid(List<Vector3Int> cells)
        {
            Tilemap requiredRoom = null;

            foreach (var cell in cells)
            {
                if (SubGridManager.OccupiedSubCells.Contains(cell)) return false;

                var room = GetRoomForSubCell(cell);
                if (room == null) return false;

                if (requiredRoom == null) requiredRoom = room;
                else if (room != requiredRoom) return false;
            }

            return true;
        }

        /// True if furniture, a workbench or a nursery covers any part of this room cell
        public bool HasItemOn(Vector3Int roomCell)
        {
            return SubGridManager.OccupiedSubCells.Any(subCell =>
                GetSamplePoints(subCell).Any(point => roomGrid.WorldToCell(point) == roomCell));
        }

        private Vector3[] GetSamplePoints(Vector3Int subCell)
        {
            var center = subGrid.GetCellCenterWorld(subCell);
            center.z = 0f;

            var r = subGrid.cellSize.x * subGrid.transform.lossyScale.x * 0.45f;

            return new[]
            {
                center,
                center + new Vector3(r, 0, 0),
                center + new Vector3(-r, 0, 0),
                center + new Vector3(r * 0.5f, r * 0.866f, 0),
                center + new Vector3(-r * 0.5f, r * 0.866f, 0),
                center + new Vector3(r * 0.5f, -r * 0.866f, 0),
                center + new Vector3(-r * 0.5f, -r * 0.866f, 0)
            };
        }

        private Tilemap GetRoomForSubCell(Vector3Int subCell)
        {
            Tilemap room = null;
            foreach (var point in GetSamplePoints(subCell))
            {
                var p = point;
                p.z = 0f;
                var roomCell = roomGrid.WorldToCell(p);
                var cellRoom = CellEditModeManager.Instance.GetCellTilemap(roomCell);

                if (cellRoom == null) return null;
                if (room == null) room = cellRoom;
                else if (cellRoom != room) return null;
            }

            return room;
        }

        #endregion

        #region Edit Mode Manager Interface

        public void OnEditModeEntered()
        {
            // if (IsSpawned) EnterEditModeServerRpc();
        }

        public void OnEditModeExited()
        {
            ClearPreview();
        }

        public void OnModeActivated()
        {
            InputManager.Instance.SwitchContext(InputContext.FurnitureEditMode);
        }

        public void OnModeDeactivated()
        {
            ClearPreview();
        }

        private void ClearPreview()
        {
            selectedFurniture = null;

            if (validTilemap != null) validTilemap.ClearAllTiles();
            if (invalidTilemap != null) invalidTilemap.ClearAllTiles();

            furniturePreview.gameObject.SetActive(false);
        }

        #endregion
    }
}