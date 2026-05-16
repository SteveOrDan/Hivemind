using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.NurseryEditMode
{
    [CreateAssetMenu(menuName = "Scriptable Objects/Nurseries Registry")]
    public class NurseriesRegistryScrObj : ScriptableObject
    {
        public List<NurseryDefinitionScrObj> nurseries;

        private Dictionary<string, NurseryDefinitionScrObj> _lookup;

        public void Init()
        {
            _lookup = new Dictionary<string, NurseryDefinitionScrObj>();
            foreach (var w in nurseries)
                _lookup.Add(w.id, w);
        }

        public NurseryDefinitionScrObj Get(string id)
        {
            return _lookup[id];
        }
    }
}