using System;
using System.Collections.Generic;
using UnityEngine;

namespace SaveAndLoad
{
    [Serializable]
    public class HiveData
    {
        public string id;
        public string name;
        public List<Vector2Int> cellPositions = new ();

        public static HiveData CreateNew(HiveSummary summary)
        {
            return new HiveData
            {
                id = summary.id,
                name = summary.name,
                cellPositions = new List<Vector2Int>()
            };
        }
    }
}