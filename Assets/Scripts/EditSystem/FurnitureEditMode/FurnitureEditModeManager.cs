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
            public FurnitureDefinition Definition;
            public List<Vector3Int> Cells;
            public GameObject Instance;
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
        [SerializeField] private GameObject furniturePrefab;
        [SerializeField] private Transform furnitureParent;
        [Space]
        [SerializeField] private GameObject spritePreviewGo;
        [SerializeField] private SpriteRenderer spritePreviewSr;
        
        [Header("Colors")]
        [SerializeField] private Color validColor = new Color(0f, 1f, 0f, 0.5f);
        [SerializeField] private Color invalidColor = new Color(1f, 0f, 0f, 0.5f);
        
        // --- Private variables ---------------------------------------------------------------------------------------
        
        private FurnitureDefinition _selectedFurniture;
        
        // TODO: Set when loading the player's hive (starting game and joining)
        private bool IsInitialized { get; set; }
        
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

        private void OnEnable()
        {
            HiveLoader.Instance.onHivesLoaded.AddListener(OnHivesLoaded);
        }

        private void OnDisable()
        {
            HiveLoader.Instance.onHivesLoaded.RemoveListener(OnHivesLoaded);
        }

        #region Initialization

        private void OnHivesLoaded(List<ulong> playersId)
        {
            
        }

        #endregion
        
        #region Enter Edit Mode
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void EnterEditModeServerRpc(RpcParams rpcParams = default)
        {
            if (!IsInitialized) return;

            ulong builderId = rpcParams.Receive.SenderClientId;

            // TODO: Sync data
            
            EnterEditModeClientRpc(builderId);
        }
        
        [Rpc(SendTo.ClientsAndHost)]
        private void EnterEditModeClientRpc(ulong builderId)
        {
            ulong localId = NetworkManager.Singleton.LocalClientId;

            // TODO: Sync to other players
        }
        
        #endregion
        
        #region Exit Edit Mode
        
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ExitEditModeServerRpc(RpcParams rpcParams = default)
        {
            if (!IsInitialized) return;

            ulong builderId = rpcParams.Receive.SenderClientId;

            // TODO: Something?
        }
        
        #endregion

        #region Rotate Furniture

        public void OnRotate(Vector3Int hoveredCell)
        {
            if (_selectedFurniture == null || !_selectedFurniture.canRotate) return;
            _rotation = (_rotation + 1) % 6;
            UpdatePreview(hoveredCell);
        }

        #endregion

        #region Mirror Furniture

        public void OnMirror(Vector3Int hoveredCell)
        {
            if (_selectedFurniture == null || !_selectedFurniture.canMirror) return;
            _mirrored = !_mirrored;
            UpdatePreview(hoveredCell);
        }

        #endregion

        #region Place Furniture

        public void TryPlace(Vector3Int hoveredCell)
        {
            if (_selectedFurniture == null) return;

            // I need to use the cell's grid (not the furniture's one)
            ulong ownerId = CellEditModeManager.Instance.GetCellOwner(CellEditModeInputHandler.Instance.HoveredCell);
            
            TryPlaceServerRpc(hoveredCell, ownerId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void TryPlaceServerRpc(Vector3Int hoveredCell, ulong ownerId)
        {
            var cells = GetFootprintSubCells(hoveredCell);
            if (!IsPlacementValid(cells)) return;
            
            // Already place it on the host
            PlaceFurniture(hoveredCell, ownerId);
            
            PlaceClientRpc(hoveredCell, ownerId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void PlaceClientRpc(Vector3Int hoveredCell, ulong ownerId)
        {
            if (!NetworkManager.IsHost)
            {
                PlaceFurniture(hoveredCell, ownerId);
            }
        }
        
        private void PlaceFurniture(Vector3Int hoveredCell, ulong ownerId)
        {
            var cells = GetFootprintSubCells(hoveredCell);
            
            foreach (Vector3Int cell in cells)
                _occupiedSubCells.Add(cell);

            Vector3 worldPos = subGrid.GetCellCenterWorld(hoveredCell);
            var newFurniture = Instantiate(
                furniturePrefab, 
                worldPos, 
                Quaternion.Euler(0f, 0f, -_rotation * 60f),
                furnitureParent);
            newFurniture.transform.localScale = new Vector3(_mirrored ? -1f : 1f, 1f, 1f);

            var sr = newFurniture.GetComponent<SpriteRenderer>();
            sr.sprite = _selectedFurniture.sprite;

            _placedFurniture.Add(new PlacedFurniture
            {
                OwnerId = ownerId,
                Definition = _selectedFurniture,
                Cells = cells,
                Instance = newFurniture,
            });

            UpdatePreview(hoveredCell);
        }

        #endregion

        #region Preview

        public void UpdatePreview(Vector3Int hoveredCell)
        {
            validTilemap.ClearAllTiles();
            invalidTilemap.ClearAllTiles();

            if (_selectedFurniture == null)
            {
                spritePreviewGo.SetActive(false);
                return;
            }

            var cells = GetFootprintSubCells(hoveredCell);
            bool valid = IsPlacementValid(cells);

            Tilemap target = valid ? validTilemap : invalidTilemap;
            foreach (Vector3Int cell in cells)
                target.SetTile(cell, previewTile);

            validTilemap.RefreshAllTiles();
            invalidTilemap.RefreshAllTiles();

            if (_selectedFurniture.sprite != null)
            {
                // TODO: Maybe I can define only _spritePreviewSr and not also the GO
                spritePreviewGo.SetActive(true);
                spritePreviewGo.transform.position = subGrid.GetCellCenterWorld(hoveredCell);
                spritePreviewGo.transform.rotation = Quaternion.Euler(0f, 0f, -_rotation * 60f);
                spritePreviewGo.transform.localScale = new Vector3(_mirrored ? -1f : 1f, 1f, 1f);
                spritePreviewSr.sprite = _selectedFurniture.sprite;
                spritePreviewSr.color = valid
                    ? new Color(validColor.r, validColor.g, validColor.b, 0.75f)
                    : new Color(invalidColor.r, invalidColor.g, invalidColor.b, 0.75f);
            }
            else
            {
                spritePreviewGo.SetActive(false);
            }
        }

        #endregion

        #region Helpers

        private List<Vector3Int> GetFootprintSubCells(Vector3Int pivot)
        {
            var result = new List<Vector3Int>();
            if (_selectedFurniture == null) return result;

            (int pq, int pr) = HexGrid.ToAxial(pivot);

            foreach (Vector2Int offset in _selectedFurniture.footprint)
            {
                (int dq, int dr) = HexGrid.TransformOffset(offset.x, offset.y, _rotation, _mirrored);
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
            if (IsSpawned) EnterEditModeServerRpc();
        }

        public void OnEditModeExited()
        {
            if (IsSpawned) ExitEditModeServerRpc();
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