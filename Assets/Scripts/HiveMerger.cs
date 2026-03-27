using System.Collections.Generic;
using System.Linq;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class HiveMerger
{
    // Axial directions, valid in axial space only
    private static readonly Vector2Int[] Directions =
    {
        new ( 1,  0),
        new (-1,  0),
        new ( 0,  1),
        new ( 0, -1),
        new ( 1, -1),
        new (-1,  1),
    };

    public static Vector2Int FindTranslation(HiveData hiveA, HiveData hiveB)
    {
        var cellsA = FlattenRooms(hiveA);
        var cellsB = FlattenRooms(hiveB);

        if (cellsA.Count == 0 || cellsB.Count == 0)
        {
            Debug.LogWarning("[HiveMerger] One or both hives have no cells.");
            return Vector2Int.zero;
        }

        var (bestT, bestScore) = FindBestTranslation(cellsA, cellsB);

        Debug.Log($"[HiveMerger] Best translation: {bestT}, touching edges: {bestScore}, total cells: {cellsA.Count + cellsB.Count}");

        return bestT;
    }

    public static Vector3 CellToWorldOffset(Vector2Int axialOffset, Tilemap referenceTilemap)
    {
        Vector2Int oddQ = AxialToOddQ(axialOffset);
        Vector3 origin = referenceTilemap.CellToWorld(Vector3Int.zero);
        Vector3 translated = referenceTilemap.CellToWorld(new Vector3Int(oddQ.x, oddQ.y, 0));
        return translated - origin;
    }
    
    public static HiveData FlattenHives(List<(HiveData hiveData, Vector2Int axialOffset)> hives)
    {
        var mergedRooms = new List<HiveRoomData>();

        foreach (var (hiveData, axialOffset) in hives)
        {
            foreach (var room in hiveData.rooms)
            {
                var offsetCells = room.cellPositions
                    .Select(cell => AxialToOddQ(OddQToAxial(cell) + axialOffset))
                    .ToList();

                mergedRooms.Add(new HiveRoomData
                {
                    id = room.id,
                    cellPositions = offsetCells
                });
            }
        }

        return HiveData.Create(
            id: "",
            name: "Flattened Hive",
            rooms: mergedRooms
        );
    }

    private static (Vector2Int bestOffset, int bestScore) FindBestTranslation(
        HashSet<Vector2Int> cellsSetA,
        HashSet<Vector2Int> cellsSetB)
    {
        var boundaryA = GetBoundary(cellsSetA);
        var boundaryB = GetBoundary(cellsSetB);

        var candidates = new HashSet<Vector2Int>();
        foreach (var a in boundaryA)
        {
            foreach (var b in boundaryB)
            {
                foreach (var d in Directions)
                {
                    candidates.Add(a - b - d);
                }
            }
        }

        var bestOffset = Vector2Int.zero;
        int bestScore = -1;

        foreach (var offset in candidates)
        {
            if (HasOverlap(cellsSetA, cellsSetB, offset))
                continue;

            int score = CountContact(cellsSetA, cellsSetB, offset);

            if (score > bestScore)
            {
                bestScore = score;
                bestOffset = offset;
            }
        }

        return (bestOffset, bestScore);
    }

    private static bool HasOverlap(HashSet<Vector2Int> cellsSetA, HashSet<Vector2Int> cellsSetB, Vector2Int offset)
    {
        foreach (var b in cellsSetB)
        {
            if (cellsSetA.Contains(b + offset))
                return true;
        }
        return false;
    }

    private static int CountContact(HashSet<Vector2Int> cellsSetA, HashSet<Vector2Int> cellsSetB, Vector2Int offset)
    {
        int score = 0;
        foreach (var b in cellsSetB)
        {
            foreach (var d in Directions)
            {
                if (cellsSetA.Contains(b + offset + d))
                    score++;
            }
        }
        return score;
    }

    private static HashSet<Vector2Int> GetBoundary(HashSet<Vector2Int> grid)
    {
        var boundary = new HashSet<Vector2Int>();
        foreach (var cell in grid)
        {
            foreach (var d in Directions)
            {
                if (!grid.Contains(cell + d))
                {
                    boundary.Add(cell);
                    break;
                }
            }
        }
        return boundary;
    }

    private static HashSet<Vector2Int> FlattenRooms(HiveData hive)
    {
        var cells = new HashSet<Vector2Int>();
        foreach (var room in hive.rooms)
            foreach (var cell in room.cellPositions)
                cells.Add(OddQToAxial(cell));
        return cells;
    }
    
    public static Vector2Int OddQToAxial(Vector2Int oddQ)
    {
        int q = oddQ.x;
        int r = oddQ.y - (oddQ.x - (oddQ.x & 1)) / 2;
        return new Vector2Int(q, r);
    }

    public static Vector2Int AxialToOddQ(Vector2Int axial)
    {
        int col = axial.x;
        int row = axial.y + (axial.x - (axial.x & 1)) / 2;
        return new Vector2Int(col, row);
    }
}