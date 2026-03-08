using System.Collections.Generic;
using UnityEngine;

namespace Building
{
    /// <summary>
    /// Defines a placeable furniture piece.
    /// Create via Assets > Create > Building > Furniture Definition.
    ///
    /// FOOTPRINT COORDINATES
    /// ─────────────────────
    /// Offsets are in axial hex coordinates (q, r) relative to the pivot cell (0,0).
    /// Axial is used instead of offset coords because rotation math only works cleanly there.
    ///
    /// Axial directions for flat-top hex:
    ///   (1, 0)  = NE      (-1, 0)  = SW
    ///   (0, 1)  = N       ( 0,-1)  = S
    ///   (1,-1)  = SE      (-1, 1)  = NW
    ///
    /// Example footprints:
    ///   Circle  (1 cell):  (0,0)
    ///   Triangle (3 cells): (0,0)  (1,0)  (0,1)
    ///   Hexagon  (7 cells): (0,0)  (1,0)  (-1,0)  (0,1)  (0,-1)  (1,-1)  (-1,1)
    /// </summary>
    [CreateAssetMenu(fileName = "FurnitureDefinition", menuName = "Building/Furniture Definition")]
    public class FurnitureDefinition : ScriptableObject
    {
        [Tooltip("Display name shown in UI.")]
        public string furnitureName;

        [Tooltip("Sprite rendered at the pivot position when placed.")]
        public Sprite sprite;

        [Tooltip("Footprint in axial (q,r) offsets from the pivot cell. See class summary for directions.")]
        public List<Vector2Int> footprint = new();

        [Tooltip("Allow 60-degree rotation steps with R key.")]
        public bool canRotate;

        [Tooltip("Allow horizontal mirror with M key.")]
        public bool canMirror;
    }
}