using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SaveAndLoad
{
    [Serializable]
    public class HiveData
    {
        public string id = Guid.NewGuid().ToString();
        public string name = "Unnamed Hive";
        public List<HiveRoomData> rooms = new();

        public static HiveData Create(string id, string name, List<HiveRoomData> rooms = null)
        {
            return new HiveData
            {
                id = id,
                name = name,
                rooms = rooms ?? new List<HiveRoomData>()
            };
        }
    }

    [Serializable]
    public class HiveRoomData
    {
        public string id;
        public List<Vector2Int> cellPositions;

        public static HiveRoomData Create(Tilemap tilemap)
        {
            var cells = new List<Vector2Int>();

            tilemap.CompressBounds();
            var bounds = tilemap.cellBounds;

            foreach (var pos in bounds.allPositionsWithin)
            {
                if (!tilemap.HasTile(pos))
                    continue;

                var cell = new Vector2Int(pos.x, pos.y);
                cells.Add(cell);
            }

            return new HiveRoomData
            {
                id = Guid.NewGuid().ToString(),
                cellPositions = cells
            };
        }
    }
}