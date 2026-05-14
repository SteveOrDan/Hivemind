using System.Collections.Generic;
using UnityEngine;

namespace EditSystem
{
    /// <summary>
    ///     Pure hex grid math. No state, no MonoBehaviour — just geometry.
    ///     Designed for a flat-top hex grid with Cell Swizzle = YXZ, where:
    ///     cell.x = visual row, cell.y = visual column
    ///     Two coordinate systems are used:
    ///     Offset (odd-q): what Unity's Grid returns from WorldToCell.
    ///     Parity-dependent arithmetic — neighbour offsets differ
    ///     between even and odd columns.
    ///     Axial (q, r):   column-and-diagonal system where arithmetic is linear.
    ///     Used for footprint offsets and rotation/mirror math.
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
                new Vector2Int(0, +1), // N
                new Vector2Int(0, -1), // S
                new Vector2Int(+1, 0), // NE
                new Vector2Int(-1, 0), // NW
                new Vector2Int(+1, -1), // SE
                new Vector2Int(-1, -1) // SW
            },
            new[] // odd column
            {
                new Vector2Int(0, +1), // N
                new Vector2Int(0, -1), // S
                new Vector2Int(+1, +1), // NE
                new Vector2Int(-1, +1), // NW
                new Vector2Int(+1, 0), // SE
                new Vector2Int(-1, 0) // SW
            }
        };

        /// <summary>Returns the 6 neighbours of a cell in offset (odd-q) coordinates.</summary>
        public static IEnumerable<Vector3Int> GetNeighbours(Vector3Int cell)
        {
            var p = cell.y & 1;
            foreach (var d in OddQ[p])
                yield return new Vector3Int(cell.x + d.y, cell.y + d.x, 0);
        }

        // ─── Axial conversions ─────────────────────────────────────────────

        public static Vector2Int OddQToAxial(Vector2Int oddQ)
        {
            var q = oddQ.y;
            var r = oddQ.x - (oddQ.y - (oddQ.y & 1)) / 2;
            return new Vector2Int(q, r);
        }

        public static Vector2Int AxialToOddQ(Vector2Int axial)
        {
            var col = axial.x;
            var row = axial.y + (axial.x - (axial.x & 1)) / 2;
            return new Vector2Int(row, col);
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
                var newQ = -q;
                var newR = q + r;
                q = newQ;
                r = newR;
            }

            for (var i = 0; i < rotationSteps; i++)
            {
                var nq = q + r;
                var nr = -q;
                q = nq;
                r = nr;
            }

            return (q, r);
        }
    }
}