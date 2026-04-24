using System.Collections.Generic;
using EditSystem.CellEditMode;
using Input;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeManager : NetworkBehaviour, IEditModeManager
    {
        private class PlacedFurniture
        {
            public ulong OwnerId;
            public FurnitureDefinitionScrObj DefinitionScrObj;
            public Vector3 WorldPosition;
        }
        
        public static FurnitureEditModeManager Instance { get; private set; }
        
        // --- References ----------------------------------------------------------------------------------------------

        [Header("References")] 
        [SerializeField] private Grid subGrid;
        [SerializeField] private Grid roomGrid;
        [SerializeField] private TileBase previewTile;
        [Space]
        [SerializeField] private Tilemap validTilemap;
        [SerializeField] private Tilemap invalidTilemap;
        [Space]
        [SerializeField] private FurniturePrefab furniturePrefab;
        [SerializeField] private Transform furnitureParent;
        [Space]
        [SerializeField] private FurniturePrefab furniturePreview;
        
        [Header("Colors")]
        [SerializeField] private Color validColor = new(0f, 1f, 0f, 0.5f);
        [SerializeField] private Color invalidColor = new(1f, 0f, 0f, 0.5f);
        
        [HideInInspector] public FurnitureDefinitionScrObj selectedFurniture;
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private int _rotation; // 0–5, each step = 60 degrees CW
        private bool _mirrored;
        
        private readonly HashSet<Vector3Int> _occupiedSubCells = new();
        private readonly List<PlacedFurniture> _placedFurniture = new();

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

        #region Place Furniture

        public void TryPlace(Vector3Int hoveredCell)
        {
            if (selectedFurniture == null) return;

            // I need to use the cell's grid (not the furniture's one)
            ulong ownerId = CellEditModeManager.Instance.GetCellOwner(CellEditModeInputHandler.Instance.HoveredCell);
            
            TryPlaceServerRpc(selectedFurniture.id, hoveredCell, _rotation, _mirrored, ownerId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TryPlaceServerRpc(string furnitureId, Vector3Int hoveredCell, int rotation, bool isMirrored, ulong ownerId)
        {
            var cells = GetFootprintSubCells(furnitureId, hoveredCell, rotation, isMirrored);
            if (!IsPlacementValid(cells)) return;
            
            // Already place it on the host
            PlaceFurniture(furnitureId, hoveredCell, rotation, isMirrored, ownerId);
            
            PlaceClientRpc(furnitureId, hoveredCell, rotation, isMirrored, ownerId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlaceClientRpc(string furnitureId, Vector3Int hoveredCell, int rotation, bool isMirrored, ulong ownerId)
        {
            if (!NetworkManager.IsHost)
            {
                PlaceFurniture(furnitureId, hoveredCell, rotation, isMirrored, ownerId);
            }
        }
        
        private void PlaceFurniture(string furnitureId, Vector3Int hoveredCell, int rotation, bool isMirrored, ulong ownerId)
        {
            FurnitureDefinitionScrObj furnitureDef = FurnitureRegistry.Instance.Get(furnitureId);

            if (furnitureDef == null) return;
            
            var cells = GetFootprintSubCells(furnitureId, hoveredCell, rotation, isMirrored);
            
            foreach (Vector3Int cell in cells)
                _occupiedSubCells.Add(cell);

            Vector3 worldPos = subGrid.GetCellCenterWorld(hoveredCell);
            var newFurniture = Instantiate(furniturePrefab, furnitureParent);
            
            newFurniture.UpdateRendering(worldPos, rotation, isMirrored, furnitureDef.sprite);

            Vector3 axialOffset = Vector3.zero;
            if (HiveRegistry.TryGet(ownerId, out var entry))
            {
                float q = entry.AxialOffset.x;
                float r = entry.AxialOffset.y;
                float width = roomGrid.cellSize.y;
                float height = roomGrid.cellSize.x;
                
                // For flat top hex, world_x = 0.75 * width * q
                // world_y = 0.5 * height * q + height * r
                axialOffset = new Vector3(
                    0.75f * width * q,
                    0.5f * height * q + height * r,
                    0f
                );
            }

            _placedFurniture.Add(new PlacedFurniture
            {
                OwnerId = ownerId,
                DefinitionScrObj = furnitureDef,
                WorldPosition = worldPos - axialOffset
            });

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
            bool valid = IsPlacementValid(cells);

            Tilemap target = valid ? validTilemap : invalidTilemap;
            foreach (Vector3Int cell in cells)
            {
                target.SetTile(cell, previewTile);
                Debug.Log($"Adding tile {cell}");
            }
            
            validTilemap.RefreshAllTiles();
            invalidTilemap.RefreshAllTiles();

            if (selectedFurniture.sprite != null)
            {
                furniturePreview.gameObject.SetActive(true);
                
                furniturePreview.UpdateRendering(subGrid.GetCellCenterWorld(hoveredCell), _rotation, _mirrored, selectedFurniture.sprite);
                furniturePreview.UpdateColor(valid
                    ? new Color(validColor.r, validColor.g, validColor.b, 0.75f)
                    : new Color(invalidColor.r, invalidColor.g, invalidColor.b, 0.75f));
            }
            else
            {
                furniturePreview.gameObject.SetActive(false);
            }
        }

        #endregion

        #region Helpers

        private List<Vector3Int> GetFootprintSubCells(string furnitureId, Vector3Int pivot, int rotation, bool isMirrored)
        {
            var result = new List<Vector3Int>();
            FurnitureDefinitionScrObj furnitureDef = FurnitureRegistry.Instance.Get(furnitureId);
            
            if (furnitureDef == null) return result;

            (int pq, int pr) = HexGrid.ToAxial(pivot);

            foreach (Vector2Int offset in furnitureDef.footprint)
            {
                (int dq, int dr) = HexGrid.TransformOffset(offset.x, offset.y, rotation, isMirrored);
                result.Add(HexGrid.FromAxial(pq + dq, pr + dr));
            }

            return result;
        }
        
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
        
        private Tilemap GetRoomForSubCell(Vector3Int subCell)
        {
            Vector3 center = subGrid.GetCellCenterWorld(subCell);
            center.z = 0f;

            float r = subGrid.cellSize.x * subGrid.transform.lossyScale.x * 0.45f;

            // TODO: Fix magic numbers
            Vector3[] samplePoints =
            {
                center,
                center + new Vector3(r, 0, 0),
                center + new Vector3(-r, 0, 0),
                center + new Vector3(r * 0.5f, r * 0.866f, 0),
                center + new Vector3(-r * 0.5f, r * 0.866f, 0),
                center + new Vector3(r * 0.5f, -r * 0.866f, 0),
                center + new Vector3(-r * 0.5f, -r * 0.866f, 0),
            };

            Tilemap room = null;
            foreach (Vector3 point in samplePoints)
            {
                Vector3 p = point;
                p.z = 0f;
                Vector3Int roomCell = roomGrid.WorldToCell(p);
                Tilemap cellRoom = CellEditModeManager.Instance.GetCellTilemap(roomCell);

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
            // if (IsSpawned) ExitEditModeServerRpc();
        }

        public void OnModeActivated()
        {
            InputManager.Instance.SwitchContext(InputContext.FurnitureEditMode);
        }

        public void OnModeDeactivated()
        {
            Debug.Log("Switched out from Furniture edit mode");
        }
        
        #endregion
    }
}
