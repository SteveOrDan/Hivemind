using System.Collections.Generic;
using System.Linq;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class HiveMerger
{
    private static readonly Vector2Int[] EvenColOffsets =
    {
        new ( 1,  0), // N
        new (-1,  0), // S
        new ( 0,  1), // NE
        new ( 0, -1), // NW
        new (-1,  1), // SE
        new (-1, -1), // SW
    };

    private static readonly Vector2Int[] OddColOffsets =
    {
        new ( 1,  0), // N
        new (-1,  0), // S
        new ( 1,  1), // NE
        new ( 1, -1), // NW
        new ( 0,  1), // SE
        new ( 0, -1), // SW
    };

    private static Vector2Int[] GetNeighborOffsets(Vector2Int cell)
    {
        return cell.y % 2 == 0 ? EvenColOffsets : OddColOffsets;
    }

    private static readonly Vector2Int[] AllOffsets =
        EvenColOffsets.Concat(OddColOffsets).Distinct().ToArray();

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

    public static Vector3 CellToWorldOffset(Vector2Int cellOffset, Tilemap referenceTilemap)
    {
        Vector3 origin = referenceTilemap.CellToWorld(Vector3Int.zero);
        Vector3 translated = referenceTilemap.CellToWorld(new Vector3Int(cellOffset.x, cellOffset.y, 0));
        return translated - origin;
    }

    private static (Vector2Int bestT, int bestScore) FindBestTranslation(
        HashSet<Vector2Int> A,
        HashSet<Vector2Int> B)
    {
        var boundaryA = GetBoundary(A);
        var boundaryB = GetBoundary(B);

        // Over-generate candidates using both even and odd column offsets.
        // T = a - b - d places (b + T) adjacent to a for some neighbor direction d.
        // Since d depends on column parity of (b + T), we try all possible offsets.
        var candidates = new HashSet<Vector2Int>();
        foreach (var a in boundaryA)
        {
            foreach (var b in boundaryB)
            {
                foreach (var d in AllOffsets)
                {
                    candidates.Add(a - b - d);
                }
            }
        }

        var bestT = Vector2Int.zero;
        int bestScore = -1;

        foreach (var T in candidates)
        {
            if (HasOverlap(A, B, T))
                continue;

            int score = CountContact(A, B, T);

            if (score > bestScore)
            {
                bestScore = score;
                bestT = T;
            }
        }

        return (bestT, bestScore);
    }

    private static bool HasOverlap(HashSet<Vector2Int> A, HashSet<Vector2Int> B, Vector2Int T)
    {
        foreach (var b in B)
        {
            if (A.Contains(b + T))
                return true;
        }
        return false;
    }

    private static int CountContact(HashSet<Vector2Int> A, HashSet<Vector2Int> B, Vector2Int T)
    {
        int score = 0;
        foreach (var b in B)
        {
            Vector2Int translated = b + T;
            foreach (var d in GetNeighborOffsets(translated))
            {
                if (A.Contains(translated + d))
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
            foreach (var d in GetNeighborOffsets(cell))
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
                cells.Add(cell);
        return cells;
    }

    public static HiveData FlattenHives(List<(HiveData hiveData, Vector2Int offset)> hives)
    {
        var mergedRooms = new List<HiveRoomData>();

        foreach (var (hiveData, offset) in hives)
        {
            foreach (var room in hiveData.rooms)
            {
                var offsetCells = room.cellPositions
                    .Select(cell => cell + offset)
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

    public static void DebugNeighbors(HiveData hive)
    {
        var cells = FlattenRooms(hive);

        Debug.Log($"[HiveMerger] All cells: {string.Join(", ", cells)}");

        var first = cells.First();
        Debug.Log($"[HiveMerger] Testing neighbors of: {first} (col={first.y}, {(first.y % 2 == 0 ? "even" : "odd")})");

        foreach (var d in GetNeighborOffsets(first))
        {
            Vector2Int neighbor = first + d;
            bool found = cells.Contains(neighbor);
            Debug.Log($"  Direction {d} -> cell {neighbor}: {(found ? "NEIGHBOR" : "not found")}");
        }
    }

    public static void DebugTranslation(HiveData hiveA, HiveData hiveB)
    {
        var cellsA = FlattenRooms(hiveA);
        var cellsB = FlattenRooms(hiveB);

        var boundaryA = GetBoundary(cellsA);
        var boundaryB = GetBoundary(cellsB);

        Debug.Log($"[HiveMerger] Cells - A: {cellsA.Count}, B: {cellsB.Count}");
        Debug.Log($"[HiveMerger] Boundary - A: {boundaryA.Count}, B: {boundaryB.Count}");

        var candidates = new HashSet<Vector2Int>();
        foreach (var a in boundaryA)
            foreach (var b in boundaryB)
                foreach (var d in AllOffsets)
                    candidates.Add(a - b - d);

        Debug.Log($"[HiveMerger] Candidates: {candidates.Count}");

        int bestScore = -1;
        Vector2Int bestT = Vector2Int.zero;

        foreach (var T in candidates)
        {
            if (HasOverlap(cellsA, cellsB, T)) continue;

            int score = CountContact(cellsA, cellsB, T);

            if (score > bestScore)
            {
                bestScore = score;
                bestT = T;
            }

            if (score > 1)
                Debug.Log($"[HiveMerger] T={T} score={score}");
        }

        Debug.Log($"[HiveMerger] Best T={bestT} score={bestScore}");
    }
}