using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    [CreateAssetMenu(menuName = "Scriptable Objects/Workbenches Registry")]
    public class WorkbenchesRegistryScrObj : ScriptableObject
    {
        public List<WorkbenchDefinitionScrObj> workbenches;

        private Dictionary<string, WorkbenchDefinitionScrObj> _lookup;

        public void Init()
        {
            _lookup = new Dictionary<string, WorkbenchDefinitionScrObj>();
            foreach (var w in workbenches)
                _lookup.Add(w.id, w);
        }

        public WorkbenchDefinitionScrObj Get(string id)
        {
            return _lookup[id];
        }
    }
}