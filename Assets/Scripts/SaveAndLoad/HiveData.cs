using System;
using System.Collections.Generic;
using System.Linq;
using EditSystem.FurnitureEditMode;
using EditSystem.NurseryEditMode;
using EditSystem.WorkbenchEditMode;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SaveAndLoad
{
    [Serializable]
    public class HiveData
    {
        public List<HiveRoomData> rooms;

        public HiveData(List<HiveRoomData> rooms = null)
        {
            this.rooms = rooms ?? new List<HiveRoomData>();
        }

        public void AddRoom(HashSet<Vector3Int> cells)
        {
            rooms.Add(new HiveRoomData
                {
                    id = Guid.NewGuid().ToString(),
                    cellPositions = new List<Vector2Int>(cells.Select(c => new Vector2Int(c.x, c.y))),
                    furniture = new List<FurnitureData>(),
                    workbenches = new List<WorkbenchData>(),
                    isLocked = false,
                    isPermaLocked = false
                }
            );
        }

        public void RemoveCell(Vector3Int cell)
        {
            var cell2D = new Vector2Int(cell.x, cell.y);

            for (var i = rooms.Count - 1; i >= 0; i--)
            {
                var room = rooms[i];

                if (room.cellPositions.Remove(cell2D))
                {
                    if (room.cellPositions.Count == 0)
                        rooms.RemoveAt(i);

                    return;
                }
            }
        }

        public void AddFurniture(FurnitureData furnitureData, Vector2Int parentRoomCell)
        {
            foreach (var room in rooms)
                if (room.cellPositions.Contains(parentRoomCell))
                {
                    room.furniture.Add(furnitureData);
                    return;
                }

            Debug.LogWarning($"Failed to add furniture! No room contained base grid coordinate {parentRoomCell}");
        }

        public void AddWorkbench(WorkbenchData workbenchData, Vector2Int parentRoomCell)
        {
            foreach (var room in rooms)
                if (room.cellPositions.Contains(parentRoomCell))
                {
                    room.workbenches.Add(workbenchData);
                    return;
                }

            Debug.LogWarning($"Failed to add workbench! No room contained base grid coordinate {parentRoomCell}");
        }
    }

    [Serializable]
    public class HiveRoomData
    {
        public string id;
        public List<Vector2Int> cellPositions;
        public List<FurnitureData> furniture;
        public List<WorkbenchData> workbenches;
        public List<NurseryData> nurseries = new();
        public bool isPermaLocked;
        public bool isLocked;

        public static HiveRoomData Create(RoomTemplate template)
        {
            var cells = new List<Vector2Int>();

            template.tilemap.CompressBounds();
            var bounds = template.tilemap.cellBounds;

            foreach (var pos in bounds.allPositionsWithin)
            {
                if (!template.tilemap.HasTile(pos))
                    continue;

                var cell = new Vector2Int(pos.x, pos.y);
                cells.Add(cell);
            }

            var furnitureData = (template.furniture ?? new List<RoomTemplate.FurnitureDataTemplate>())
                .Select(f => new FurnitureData
                {
                    id = f.definitionScrObj.id,
                    pivotCellPosition = f.pivotCellPosition,
                    rotationAngle = f.rotationAngle,
                    isMirrored = f.isMirrored
                })
                .ToList();

            var workbenchData = (template.workbenches ?? new List<RoomTemplate.WorkbenchDataTemplate>())
                .Select(w => new WorkbenchData
                {
                    id = w.definition.id,
                    pivotCellPosition = w.pivotCellPosition,
                    rotationAngle = w.rotationAngle,
                    isMirrored = w.isMirrored
                })
                .ToList();
            
            var nurseryData = (template.nurseries ?? new List<RoomTemplate.NurseryDataTemplate>())
                .Select(w => new NurseryData
                {
                    id = w.definition.id,
                    pivotCellPosition = w.pivotCellPosition
                })
                .ToList();

            return new HiveRoomData
            {
                id = Guid.NewGuid().ToString(),
                cellPositions = cells,
                furniture = furnitureData,
                workbenches = workbenchData,
                nurseries = nurseryData,
                isPermaLocked = template.isPermaLocked,
                isLocked = template.isLocked
            };
        }
    }

    [Serializable]
    public struct RoomTemplate
    {
        public Tilemap tilemap;
        public bool isPermaLocked;
        public bool isLocked;
        public List<FurnitureDataTemplate> furniture;
        public List<WorkbenchDataTemplate> workbenches;
        public List<NurseryDataTemplate> nurseries;

        [Serializable]
        public struct FurnitureDataTemplate
        {
            public FurnitureDefinitionScrObj definitionScrObj;
            public Vector2Int pivotCellPosition;
            public int rotationAngle;
            public bool isMirrored;
        }

        [Serializable]
        public struct WorkbenchDataTemplate
        {
            public WorkbenchDefinitionScrObj definition;
            public Vector2Int pivotCellPosition;
            public int rotationAngle;
            public bool isMirrored;
        }

        [Serializable]
        public struct NurseryDataTemplate
        {
            public NurseryDefinitionScrObj definition;
            public Vector2Int pivotCellPosition;
        }
    }

    [Serializable]
    public struct FurnitureData
    {
        public string id;
        public Vector2Int pivotCellPosition;
        public int rotationAngle;
        public bool isMirrored;
    }

    [Serializable]
    public struct WorkbenchData
    {
        public string id;
        public Vector2Int pivotCellPosition;
        public int rotationAngle;
        public bool isMirrored;
    }
    
    [Serializable]
    public struct NurseryData
    {
        public string id;
        public Vector2Int pivotCellPosition;
    }
}