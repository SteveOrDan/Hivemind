using System.Collections.Generic;
using UnityEngine;

namespace EditSystem
{
    public static class SubGridManager
    {
        public static readonly HashSet<Vector3Int> OccupiedSubCells = new();
    }
}