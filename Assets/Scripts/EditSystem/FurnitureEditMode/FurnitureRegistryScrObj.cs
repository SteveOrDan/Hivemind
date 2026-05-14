using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    [CreateAssetMenu(menuName = "Scriptable Objects/Furniture Registry")]
    public class FurnitureRegistryScrObj : ScriptableObject
    {
        public List<FurnitureDefinitionScrObj> furnitures;

        private Dictionary<string, FurnitureDefinitionScrObj> _lookup;

        public void Init()
        {
            _lookup = new Dictionary<string, FurnitureDefinitionScrObj>();
            foreach (var f in furnitures)
                _lookup.Add(f.id, f);
        }

        public FurnitureDefinitionScrObj Get(string id)
        {
            return _lookup[id];
        }
    }
}