using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EditSystem;
using EditSystem.CellEditMode;
using EditSystem.FurnitureEditMode;
using EditSystem.WorkbenchEditMode;
using SaveAndLoad;
using UI.Loading;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

public class HiveLoader : MonoBehaviour, ILoadable
{
    public static HiveLoader Instance { get; private set; }
    
    [Header("Cells")]
    [SerializeField] private TileBase cellTile;
    
    [SerializeField] private Transform gridParent;
    [SerializeField] private PlayerHive playerHivePrefab;
    [SerializeField] private Tilemap tilemapPrefab;

    [Header("Furniture")] 
    [SerializeField] private Grid subGrid;
    [SerializeField] private Furniture furniturePrefab;
    [SerializeField] private Transform furnitureParent;
    
    [Header("Workbenches")]
    [SerializeField] private Workbench workbenchesPrefab;
    [SerializeField] private Transform workbenchesParent;
    
    private const int CellsBuiltPerFrame = 25;
    
    [HideInInspector] public UnityEvent<List<ulong>> onHivesLoaded;

    public float InitProgress { get; private set; }
    public bool IsInitialized { get; private set; }
    public void Reset()
    {
        InitProgress = 0f;
        IsInitialized = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        
        Reset();
    }
    
    private void Update()
    {
        if (Keyboard.current.pKey.wasPressedThisFrame)
        {
            HiveRegistry.DebugRegistry();
        }
    }

    public void Load(NetworkHiveData data)
    {
        Reset();
        StartCoroutine(BuildHives(new List<NetworkHiveData>{ data }));
    }

    public void LoadMultiple(List<NetworkHiveData> data)
    {
        Reset();
        StartCoroutine(BuildHives(data));
    }

    private IEnumerator BuildHives(List<NetworkHiveData> data)
    {
        int totalCells = data.Sum(d => d.hiveData.rooms.Sum(r => r.cellPositions.Count));
        int builtCells = 0;

        bool anyNewPlayer = false;

        foreach (NetworkHiveData playerData in data)
        {
            // Skip players that are already fully registered from a previous BuildHives call
            if (HiveRegistry.TryGet(playerData.playerId, out var existing) && existing.PlayerHive != null)
                continue;

            anyNewPlayer = true;

            PlayerHive playerHive = Instantiate(playerHivePrefab, gridParent);

            // Assign PlayerNumTag based on current registry size before inserting
            PlayerNumTag playerTag = (PlayerNumTag)HiveRegistry.GetAllPlayerIds().Count;
            playerHive.SetPlayerNumTag(playerTag);

            if (HiveRegistry.TryGet(playerData.playerId, out var newPlayerHive))
            {
                newPlayerHive.PlayerNumTag = playerTag;
                newPlayerHive.HiveData = playerData.hiveData;
                newPlayerHive.PlayerHive = playerHive;
                newPlayerHive.AxialOffset = playerData.axialOffset;
            }
            else
            {
                HiveRegistry.HiveEntry entry = new(
                    playerNumTag: playerTag,
                    hiveData: playerData.hiveData,
                    playerHive: playerHive,
                    axialOffset: playerData.axialOffset
                );

                HiveRegistry.Register(playerData.playerId, entry);
            }

            foreach (HiveRoomData room in playerData.hiveData.rooms)
            {
                Tilemap newTilemap = Instantiate(tilemapPrefab, playerHive.roomsParent);
                HiveRegistry.RegisterTilemap(newTilemap, playerData.playerId);

                // Build cells
                foreach (Vector2Int cell in room.cellPositions)
                {
                    BuildCell(cell, newTilemap, playerData.axialOffset);
                    builtCells++;
                    InitProgress = (float)builtCells / totalCells;
                    if (builtCells % CellsBuiltPerFrame == 0)
                        yield return null;
                }
                
                // Place furniture
                foreach (var furniture in room.furniture)
                {
                    PlaceFurniture(furniture, playerData.axialOffset);
                }
                
                // Place workbenches
                foreach (var workbench in room.workbenches)
                {
                    PlaceWorkbench(workbench, playerData.axialOffset);
                }
                
                // TODO: Evaluate buffs for the room and apply them
                
            }
            
            // Set resources
            ResourcesManager.Instance.RegisterPlayer(playerData.playerId, playerData.playerResources);
        }

        IsInitialized = true;

        if (!anyNewPlayer) yield break;

        onHivesLoaded?.Invoke(data.Select(d => d.playerId).ToList());
    }

    private void BuildCell(Vector2Int position, Tilemap targetTilemap, Vector2Int axialOffset)
    {
        Vector2Int cellPosition = HexGrid.AxialToOddQ(HexGrid.OddQToAxial(position) + axialOffset);
        
        targetTilemap.SetTile(new Vector3Int(cellPosition.x, cellPosition.y, 0), cellTile);
    }

    private void PlaceFurniture(FurnitureData furniture, Vector2Int axialOffset)
    {
        var cells = FurnitureEditModeManager.Instance.GetFootprintSubCells(
            furniture.id, 
            new Vector3Int(furniture.pivotCellPosition.x, furniture.pivotCellPosition.y), 
            furniture.rotationAngle, 
            furniture.isMirrored);
            
        foreach (Vector3Int cell in cells)
            SubGridManager.OccupiedSubCells.Add(cell);
        
        Vector2Int cellPosition = HexGrid.AxialToOddQ(
            HexGrid.OddQToAxial(furniture.pivotCellPosition) + axialOffset * 4);
        Vector3Int finalTargetCell = new Vector3Int(cellPosition.x, cellPosition.y, 0);

        Vector3 finalPos = subGrid.GetCellCenterWorld(finalTargetCell);
        
        var placedFurniture = Instantiate(furniturePrefab, furnitureParent);
        
        placedFurniture.Init(
            FurnitureRegistry.Instance.Get(furniture.id),
            finalPos,
            furniture.rotationAngle,
            furniture.isMirrored,
            FurnitureRegistry.Instance.Get(furniture.id).sprite
        );
    }

    private void PlaceWorkbench(WorkbenchData workbench, Vector2Int axialOffset)
    {
        var cells = WorkbenchEditModeManager.Instance.GetFootprintSubCells(
            workbench.id, 
            new Vector3Int(workbench.pivotCellPosition.x, workbench.pivotCellPosition.y), 
            workbench.rotationAngle, 
            workbench.isMirrored);
            
        foreach (Vector3Int cell in cells)
            SubGridManager.OccupiedSubCells.Add(cell);
        
        Vector2Int cellPosition = HexGrid.AxialToOddQ(
            HexGrid.OddQToAxial(workbench.pivotCellPosition) + axialOffset);
        Vector3Int finalTargetCell = new Vector3Int(cellPosition.x, cellPosition.y, 0);

        Vector3 finalPos = subGrid.GetCellCenterWorld(finalTargetCell);
        
        var placedWorkbench = Instantiate(workbenchesPrefab, workbenchesParent);
        
        placedWorkbench.Init(
            WorkbenchesRegistry.Instance.Get(workbench.id),
            finalPos,
            workbench.rotationAngle,
            workbench.isMirrored,
            WorkbenchesRegistry.Instance.Get(workbench.id).sprite
        );
    }

    public void DestroyAllHives()
    {
        foreach (Transform child in gridParent.transform)
        {
            Destroy(child.gameObject);
        }
    }
}