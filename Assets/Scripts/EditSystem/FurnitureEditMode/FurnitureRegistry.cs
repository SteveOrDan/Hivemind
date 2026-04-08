using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    [CreateAssetMenu(menuName="Scriptable Objects/Furniture Registry")]
    public class FurnitureRegistry : ScriptableObject
    {
        public List<FurnitureDefinition> furnitures;

        private Dictionary<string, FurnitureDefinition> _lookup;

        public void Init()
        {
            _lookup = new Dictionary<string, FurnitureDefinition>();
            foreach (var f in furnitures)
                _lookup.Add(f.id, f);
        }

        public FurnitureDefinition Get(string id)
        {
            return _lookup[id];
        }
    }
}