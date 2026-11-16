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

    // The sub-grid is 4x finer than the cell grid. An axial offset of (1, 0)
    // at the cell level corresponds to (4, 0) at the sub-grid level.
    // Use this constant everywhere we translate from cell-axial to sub-grid.
    private const int SubGridScale = 4;

    [Header("Cells")] [SerializeField] private TileBase cellTile;

    [SerializeField] private Transform gridParent;
    [SerializeField] private PlayerHive playerHivePrefab;
    [SerializeField] private Tilemap tilemapPrefab;

    [Header("Furniture")] [SerializeField] private Grid subGrid;

    [SerializeField] private Furniture furniturePrefab;
    [SerializeField] private Transform furnitureParent;

    [Header("Workbenches")] [SerializeField] private Workbench workbenchesPrefab;
    [SerializeField] private Transform workbenchesParent;

    [Header("Nurseries")] [SerializeField] private Nursery nurseryPrefab;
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

    // ─── World offset utility ─────────────────────────────────────────
    //
    // Translates a sub-grid pivotCellPosition stored in a player's LOCAL
    // hive space (i.e. before the merge) into the merged world's sub-grid
    // odd-q coordinate. Use this everywhere — furniture, workbench, nursery,
    // anything else that lives on the sub-grid — so they stay consistent.
    private static Vector2Int TranslateSubGridPivot(Vector2Int localPivot, Vector2Int axialCellOffset)
    {
        return HexGrid.AxialToOddQ(
            HexGrid.OddQToAxial(localPivot) + axialCellOffset * SubGridScale);
    }

    // Bees move in world-space, not on cells. To translate a bee position
    // from a player's local view to the merged world, we compute the
    // world-space delta corresponding to the player's axial cell offset.
    // Same Grid is used for tile placement so the delta is exact.
    public Vector3 WorldDeltaForCellAxialOffset(Vector2Int axialCellOffset)
    {
        if (subGrid == null) return Vector3.zero;
        var subOffsetOddQ = HexGrid.AxialToOddQ(axialCellOffset * SubGridScale);
        var originWorld = subGrid.GetCellCenterWorld(new Vector3Int(0, 0, 0));
        var shiftedWorld = subGrid.GetCellCenterWorld(new Vector3Int(subOffsetOddQ.x, subOffsetOddQ.y, 0));
        return shiftedWorld - originWorld;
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

            // AFTER
            var allPlayerIds = HiveRegistry.GetAllPlayerIds()
                .Concat(data.Select(d => d.playerId))
                .Distinct()
                .OrderBy(id => id)
                .ToList();
            var rank = allPlayerIds.IndexOf(playerData.playerId);
            var playerTag = (PlayerNumTag)Mathf.Min(rank, (int)PlayerNumTag.P4);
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
                foreach (var furniture in room.furniture)
                    PlaceFurniture(furniture, playerData.axialOffset);

                // Place workbenches
                foreach (var workbench in room.workbenches)
                    PlaceWorkbench(workbench, playerData.axialOffset);

                // Place nurseries — tagged with the owning player so queens
                // can find their own nursery later.
                foreach (var nursery in room.nurseries)
                    PlaceNursery(nursery, playerData.axialOffset, playerData.playerId);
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

    // All three of these used to disagree about whether to multiply axialOffset
    // by SubGridScale. They now all go through TranslateSubGridPivot. As a
    // bonus, the OccupiedSubCells set is also fed the TRANSLATED footprint
    // cells, not the untranslated ones — so collision checks in the merged
    // world line up with what you see on screen.

    private void PlaceFurniture(FurnitureData furniture, Vector2Int axialOffset)
    {
        var translatedPivot = TranslateSubGridPivot(furniture.pivotCellPosition, axialOffset);
        var dx = translatedPivot.x - furniture.pivotCellPosition.x;
        var dy = translatedPivot.y - furniture.pivotCellPosition.y;

        var localCells = FurnitureEditModeManager.Instance.GetFootprintSubCells(
            furniture.id,
            new Vector3Int(furniture.pivotCellPosition.x, furniture.pivotCellPosition.y),
            furniture.rotationAngle,
            furniture.isMirrored);

        foreach (var cell in localCells)
            SubGridManager.OccupiedSubCells.Add(new Vector3Int(cell.x + dx, cell.y + dy, cell.z));

        var finalTargetCell = new Vector3Int(translatedPivot.x, translatedPivot.y, 0);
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
        var translatedPivot = TranslateSubGridPivot(workbench.pivotCellPosition, axialOffset);
        var dx = translatedPivot.x - workbench.pivotCellPosition.x;
        var dy = translatedPivot.y - workbench.pivotCellPosition.y;

        var localCells = WorkbenchEditModeManager.Instance.GetFootprintSubCells(
            workbench.id,
            new Vector3Int(workbench.pivotCellPosition.x, workbench.pivotCellPosition.y),
            workbench.rotationAngle,
            workbench.isMirrored);

        foreach (var cell in localCells)
            SubGridManager.OccupiedSubCells.Add(new Vector3Int(cell.x + dx, cell.y + dy, cell.z));

        var finalTargetCell = new Vector3Int(translatedPivot.x, translatedPivot.y, 0);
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

    private void PlaceNursery(NurseryData nursery, Vector2Int axialOffset, ulong ownerPlayerId)
    {
        var translatedPivot = TranslateSubGridPivot(nursery.pivotCellPosition, axialOffset);
        var dx = translatedPivot.x - nursery.pivotCellPosition.x;
        var dy = translatedPivot.y - nursery.pivotCellPosition.y;

        var localCells = NurseriesManager.Instance.GetFootprintSubCells(
            nursery.id,
            new Vector3Int(nursery.pivotCellPosition.x, nursery.pivotCellPosition.y));

        foreach (var cell in localCells)
            SubGridManager.OccupiedSubCells.Add(new Vector3Int(cell.x + dx, cell.y + dy, cell.z));

        var finalTargetCell = new Vector3Int(translatedPivot.x, translatedPivot.y, 0);
        var finalPos = subGrid.GetCellCenterWorld(finalTargetCell);

        var placedNursery = Instantiate(nurseryPrefab, nurseryParent);
        placedNursery.Init(
            NurseriesRegistry.Instance.Get(nursery.id),
            finalPos,
            NurseriesRegistry.Instance.Get(nursery.id).sprite
        );

        // Tag the nursery with its owning player so queens can later filter for
        // "my own nursery only" via NurseriesManager.GetFirstAvailableNurseryFor.
        placedNursery.SetOwnerPlayerId(ownerPlayerId);
    }

    public void RemoveHive(ulong playerId)
    {
        if (!HiveRegistry.TryGet(playerId, out var entry)) return;

        if (entry.HiveData != null && entry.HiveData.rooms != null)
            foreach (var room in entry.HiveData.rooms)
            {
                if (room.furniture != null)
                    foreach (var furniture in room.furniture)
                    {
                        var localCells = FurnitureEditModeManager.Instance.GetFootprintSubCells(
                            furniture.id,
                            new Vector3Int(furniture.pivotCellPosition.x, furniture.pivotCellPosition.y),
                            furniture.rotationAngle,
                            furniture.isMirrored);
                        var position = ReleaseSubCells(localCells, furniture.pivotCellPosition, entry.AxialOffset);
                        DestroyPlacedAt(FurnitureRegistry.Instance.PlacedFurniture, position);
                    }

                if (room.workbenches != null)
                    foreach (var workbench in room.workbenches)
                    {
                        var localCells = WorkbenchEditModeManager.Instance.GetFootprintSubCells(
                            workbench.id,
                            new Vector3Int(workbench.pivotCellPosition.x, workbench.pivotCellPosition.y),
                            workbench.rotationAngle,
                            workbench.isMirrored);
                        var position = ReleaseSubCells(localCells, workbench.pivotCellPosition, entry.AxialOffset);
                        DestroyPlacedAt(WorkbenchesRegistry.Instance.PlacedWorkbenches, position);
                    }

                if (room.nurseries != null)
                    foreach (var nursery in room.nurseries)
                    {
                        var localCells = NurseriesManager.Instance.GetFootprintSubCells(
                            nursery.id,
                            new Vector3Int(nursery.pivotCellPosition.x, nursery.pivotCellPosition.y));
                        var position = ReleaseSubCells(localCells, nursery.pivotCellPosition, entry.AxialOffset);
                        DestroyPlacedAt(NurseriesManager.Instance.Nurseries, position);
                    }
            }

        if (entry.PlayerHive != null) Destroy(entry.PlayerHive.gameObject);

        HiveRegistry.Unregister(playerId);

        if (CellEditModeManager.Instance != null)
            CellEditModeManager.Instance.RemovePlayerCells(playerId);
    }

    private Vector3 ReleaseSubCells(List<Vector3Int> localCells, Vector2Int localPivot, Vector2Int axialOffset)
    {
        var translatedPivot = TranslateSubGridPivot(localPivot, axialOffset);
        var dx = translatedPivot.x - localPivot.x;
        var dy = translatedPivot.y - localPivot.y;

        foreach (var cell in localCells)
            SubGridManager.OccupiedSubCells.Remove(new Vector3Int(cell.x + dx, cell.y + dy, cell.z));

        return subGrid.GetCellCenterWorld(new Vector3Int(translatedPivot.x, translatedPivot.y, 0));
    }

    private static void DestroyPlacedAt<T>(List<T> placed, Vector3 position) where T : Component
    {
        for (var i = placed.Count - 1; i >= 0; i--)
        {
            var item = placed[i];

            if (item == null)
            {
                placed.RemoveAt(i);
                continue;
            }

            if ((item.transform.position - position).sqrMagnitude > 0.0001f) continue;

            Destroy(item.gameObject);
            placed.RemoveAt(i);
            return;
        }
    }

    public void DestroyAllHives()
    {
        foreach (Transform child in gridParent.transform) Destroy(child.gameObject);

        if (FurnitureRegistry.Instance != null)
        {
            foreach (var furniture in FurnitureRegistry.Instance.PlacedFurniture)
                if (furniture != null)
                    Destroy(furniture.gameObject);

            FurnitureRegistry.Instance.PlacedFurniture.Clear();
        }

        if (WorkbenchesRegistry.Instance != null)
        {
            foreach (var workbench in WorkbenchesRegistry.Instance.PlacedWorkbenches)
                if (workbench != null)
                    Destroy(workbench.gameObject);

            WorkbenchesRegistry.Instance.PlacedWorkbenches.Clear();
        }

        if (NurseriesManager.Instance != null)
        {
            foreach (var nursery in NurseriesManager.Instance.Nurseries)
                if (nursery != null)
                    Destroy(nursery.gameObject);

            NurseriesManager.Instance.Nurseries.Clear();
        }

        SubGridManager.OccupiedSubCells.Clear();

        if (CellEditModeManager.Instance != null)
            CellEditModeManager.Instance.ResetHiveState();
    }
}