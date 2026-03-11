using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class HiveMerger : MonoBehaviour
{
    [Header("Tilemaps")]
    public Tilemap tilemapA;
    public Tilemap tilemapB;
    public Tilemap tilemapOutput;

    // Axial directions for flat-top hexagons.
    private static readonly Vector2Int[] Directions =
    {
        new ( 1,  0),
        new (-1,  0),
        new ( 0,  1),
        new ( 0, -1),
        new ( 1, -1),
        new (-1,  1),
    };

    void Start()
    {
        RunMerge();
    }

    private void RunMerge()
    {
        if (tilemapA == null || tilemapB == null || tilemapOutput == null)
        {
            Debug.LogError("[HexGridMerger] One or more Tilemap references are not assigned.");
            return;
        }

        var (cellsA, tilesA) = ReadTilemap(tilemapA);
        var (cellsB, tilesB) = ReadTilemap(tilemapB);

        if (cellsA.Count == 0 || cellsB.Count == 0)
        {
            Debug.LogWarning("[HexGridMerger] One or both input Tilemaps are empty.");
            return;
        }

        var (bestT, bestScore) = FindBestTranslation(cellsA, cellsB);

        Debug.Log($"[HexGridMerger] Best translation: {bestT}, touching pairs: {bestScore}, total cells: {cellsA.Count + cellsB.Count}");

        WriteToTilemap(tilemapOutput, cellsA, tilesA, Vector2Int.zero);
        WriteToTilemap(tilemapOutput, cellsB, tilesB, bestT);
    }

    // ---------------------------------------------------------------------------
    // Core algorithm
    // ---------------------------------------------------------------------------

    private (Vector2Int bestT, int bestScore) FindBestTranslation(
        HashSet<Vector2Int> A,
        HashSet<Vector2Int> B)
    {
        var boundaryA = GetBoundary(A);
        var boundaryB = GetBoundary(B);

        // T = a - b - d places (b + T) adjacent to a in direction d.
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
            foreach (var d in Directions)
            {
                if (A.Contains(b + T + d))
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

    // ---------------------------------------------------------------------------
    // Tilemap I/O
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Reads all non-empty cells from a Tilemap.
    /// Returns a set of axial coordinates and a matching dictionary of TileBase references.
    /// </summary>
    private static (HashSet<Vector2Int> cells, Dictionary<Vector2Int, TileBase> tiles) ReadTilemap(Tilemap tilemap)
    {
        var cells = new HashSet<Vector2Int>();
        var tiles = new Dictionary<Vector2Int, TileBase>();

        tilemap.CompressBounds();
        var bounds = tilemap.cellBounds;

        foreach (var pos in bounds.allPositionsWithin)
        {
            if (!tilemap.HasTile(pos))
                continue;

            var cell = new Vector2Int(pos.x, pos.y);
            cells.Add(cell);
            tiles[cell] = tilemap.GetTile(pos);
        }

        return (cells, tiles);
    }

    /// <summary>
    /// Writes a set of cells (offset by T) onto the output Tilemap,
    /// preserving the original TileBase of each cell.
    /// </summary>
    private static void WriteToTilemap(
        Tilemap output,
        HashSet<Vector2Int> cells,
        Dictionary<Vector2Int, TileBase> tiles,
        Vector2Int T)
    {
        foreach (var cell in cells)
        {
            var dest = cell + T;
            var pos = new Vector3Int(dest.x, dest.y, 0);
            output.SetTile(pos, tiles[cell]);
        }
    }
}