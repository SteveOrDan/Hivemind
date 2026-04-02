using System.Collections.Generic;
using UnityEngine;

namespace EditSystem
{
    /// <summary>
    /// Pure hex grid math. No state, no MonoBehaviour — just geometry.
    ///
    /// Designed for a flat-top hex grid with Cell Swizzle = YXZ, where:
    ///   cell.x = visual row, cell.y = visual column
    ///
    /// Two coordinate systems are used:
    ///   Offset (odd-q): what Unity's Grid returns from WorldToCell.
    ///                   Parity-dependent arithmetic — neighbour offsets differ
    ///                   between even and odd columns.
    ///   Axial (q, r):   column-and-diagonal system where arithmetic is linear.
    ///                   Used for footprint offsets and rotation/mirror math.
    /// </summary>
    public static class HexGrid
    {
        // Flat-top odd-q neighbour offsets. Vector2Int = (deltaCol, deltaRow).
        // YXZ swizzle maps: deltaCol -> cell.y, deltaRow -> cell.x
        // [0] = even column, [1] = odd column
        private static readonly Vector2Int[][] OddQ =
        {
            new[] // even column
            {
                new Vector2Int( 0, +1), // N
                new Vector2Int( 0, -1), // S
                new Vector2Int(+1,  0), // NE
                new Vector2Int(-1,  0), // NW
                new Vector2Int(+1, -1), // SE
                new Vector2Int(-1, -1), // SW
            },
            new[] // odd column
            {
                new Vector2Int( 0, +1), // N
                new Vector2Int( 0, -1), // S
                new Vector2Int(+1, +1), // NE
                new Vector2Int(-1, +1), // NW
                new Vector2Int(+1,  0), // SE
                new Vector2Int(-1,  0), // SW
            },
        };

        /// <summary>Returns the 6 neighbours of a cell in offset (odd-q) coordinates.</summary>
        public static IEnumerable<Vector3Int> GetNeighbours(Vector3Int cell)
        {
            int p = cell.y & 1;
            foreach (Vector2Int d in OddQ[p])
                yield return new Vector3Int(cell.x + d.y, cell.y + d.x, 0);
        }

        // ─── Axial conversions ─────────────────────────────────────────────
        //
        // With YXZ swizzle: cell.y = visual column (q), cell.x = visual row.
        // Flat-top odd-q to axial:
        //   axial q = cell.y
        //   axial r = cell.x - (cell.y - (cell.y & 1)) / 2

        public static (int q, int r) ToAxial(Vector3Int cell)
        {
            int q = cell.y;
            int r = cell.x - (cell.y - (cell.y & 1)) / 2;
            return (q, r);
        }

        public static Vector3Int FromAxial(int q, int r)
        {
            int col = q;
            int row = r + (q - (q & 1)) / 2;
            return new Vector3Int(row, col, 0);
        }

        // ─── Footprint transforms ──────────────────────────────────────────
        //
        // All transforms operate in axial space where the math is linear.
        //
        // 60° CW rotation:   (q, r) → (q+r, -q)   applied once per step
        // Mirror horizontal: (q, r) → (-q-r, r)    flip across the r axis

        public static (int q, int r) TransformOffset(int q, int r, int rotationSteps, bool mirrored)
        {
            // Screen-space horizontal flip in axial coordinates.
            // world_x = (3/2)*q, world_y = (√3/2)*q + √3*r
            // Flipping world_x: q → -q. To keep world_y the same, r → q+r.
            // This exactly matches localScale.x = -1 on the sprite.
            if (mirrored)
            {
                int newQ = -q;
                int newR = q + r;
                q = newQ;
                r = newR;
            }

            for (int i = 0; i < rotationSteps; i++)
            {
                int nq = q + r;
                int nr = -q;
                q = nq;
                r = nr;
            }

            return (q, r);
        }
    }
}