using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EditSystem;
using EditSystem.CellEditMode;
using EditSystem.FurnitureEditMode;
using EditSystem.NurseryEditMode;
using EditSystem.WorkbenchEditMode;
using SaveAndLoad;
using UI.Loading;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

public class HiveLoader : MonoBehaviour, ILoadable
{
    private const int CellsBuiltPerFrame = 25;

    [Header("Cells")] [SerializeField] private TileBase cellTile;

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
    
    [Header("Workbenches")] 
    [SerializeField] private Nursery nurseryPrefab;
    [SerializeField] private Transform nurseryParent;

    [HideInInspector] public UnityEvent<List<ulong>> onHivesLoaded;
    public static HiveLoader Instance { get; private set; }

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
        if (Keyboard.current.pKey.wasPressedThisFrame) HiveRegistry.DebugRegistry();
    }

    public float InitProgress { get; private set; }
    public bool IsInitialized { get; private set; }

    public void Reset()
    {
        InitProgress = 0f;
        IsInitialized = false;
    }

    public void Load(NetworkHiveData data)
    {
        Reset();
        StartCoroutine(BuildHives(new List<NetworkHiveData> { data }));
    }

    public void LoadMultiple(List<NetworkHiveData> data)
    {
        Reset();
        StartCoroutine(BuildHives(data));
    }

    private IEnumerator BuildHives(List<NetworkHiveData> data)
    {
        var totalCells = data.Sum(d => d.hiveData.rooms.Sum(r => r.cellPositions.Count));
        var builtCells = 0;

        var anyNewPlayer = false;

        foreach (var playerData in data)
        {
            // Skip players that are already fully registered from a previous BuildHives call
            if (HiveRegistry.TryGet(playerData.playerId, out var existing) && existing.PlayerHive != null)
                continue;

            anyNewPlayer = true;

            var playerHive = Instantiate(playerHivePrefab, gridParent);

            // Assign PlayerNumTag based on current registry size before inserting
            var playerTag = (PlayerNumTag)HiveRegistry.GetAllPlayerIds().Count;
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
                    playerTag,
                    playerData.hiveData,
                    playerHive: playerHive,
                    axialOffset: playerData.axialOffset
                );

                HiveRegistry.Register(playerData.playerId, entry);
            }

            foreach (var room in playerData.hiveData.rooms)
            {
                var newTilemap = Instantiate(tilemapPrefab, playerHive.roomsParent);
                HiveRegistry.RegisterTilemap(newTilemap, playerData.playerId);

                // Build cells
                foreach (var cell in room.cellPositions)
                {
                    BuildCell(cell, newTilemap, playerData.axialOffset);
                    builtCells++;
                    InitProgress = (float)builtCells / totalCells;
                    if (builtCells % CellsBuiltPerFrame == 0)
                        yield return null;
                }

                // Place furniture
                foreach (var furniture in room.furniture) PlaceFurniture(furniture, playerData.axialOffset);

                // Place workbenches
                foreach (var workbench in room.workbenches) PlaceWorkbench(workbench, playerData.axialOffset);

                // Place nurseries
                foreach (var nursery in room.nurseries) PlaceNursery(nursery, playerData.axialOffset);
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
        var cellPosition = HexGrid.AxialToOddQ(HexGrid.OddQToAxial(position) + axialOffset);

        targetTilemap.SetTile(new Vector3Int(cellPosition.x, cellPosition.y, 0), cellTile);
    }

    private void PlaceFurniture(FurnitureData furniture, Vector2Int axialOffset)
    {
        var cells = FurnitureEditModeManager.Instance.GetFootprintSubCells(
            furniture.id,
            new Vector3Int(furniture.pivotCellPosition.x, furniture.pivotCellPosition.y),
            furniture.rotationAngle,
            furniture.isMirrored);

        foreach (var cell in cells)
            SubGridManager.OccupiedSubCells.Add(cell);

        var cellPosition = HexGrid.AxialToOddQ(
            HexGrid.OddQToAxial(furniture.pivotCellPosition) + axialOffset * 4);
        var finalTargetCell = new Vector3Int(cellPosition.x, cellPosition.y, 0);

        var finalPos = subGrid.GetCellCenterWorld(finalTargetCell);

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

        foreach (var cell in cells)
            SubGridManager.OccupiedSubCells.Add(cell);

        var cellPosition = HexGrid.AxialToOddQ(
            HexGrid.OddQToAxial(workbench.pivotCellPosition) + axialOffset);
        var finalTargetCell = new Vector3Int(cellPosition.x, cellPosition.y, 0);

        var finalPos = subGrid.GetCellCenterWorld(finalTargetCell);

        var placedWorkbench = Instantiate(workbenchesPrefab, workbenchesParent);

        placedWorkbench.Init(
            WorkbenchesRegistry.Instance.Get(workbench.id),
            finalPos,
            workbench.rotationAngle,
            workbench.isMirrored,
            WorkbenchesRegistry.Instance.Get(workbench.id).sprite
        );
    }
    
    private void PlaceNursery(NurseryData nursery, Vector2Int axialOffset)
    {
        var cells = NurseriesManager.Instance.GetFootprintSubCells(
            nursery.id,
            new Vector3Int(nursery.pivotCellPosition.x, nursery.pivotCellPosition.y));

        foreach (var cell in cells)
            SubGridManager.OccupiedSubCells.Add(cell);

        var cellPosition = HexGrid.AxialToOddQ(
            HexGrid.OddQToAxial(nursery.pivotCellPosition) + axialOffset);
        var finalTargetCell = new Vector3Int(cellPosition.x, cellPosition.y, 0);

        var finalPos = subGrid.GetCellCenterWorld(finalTargetCell);

        var placedNursery = Instantiate(nurseryPrefab, nurseryParent);

        placedNursery.Init(
            NurseriesRegistry.Instance.Get(nursery.id),
            finalPos,
            NurseriesRegistry.Instance.Get(nursery.id).sprite
        );
    }

    public void DestroyAllHives()
    {
        foreach (Transform child in gridParent.transform) Destroy(child.gameObject);
    }
}