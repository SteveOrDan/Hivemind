using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchesRegistry : MonoBehaviour
    {
        public static WorkbenchesRegistry Instance { get; private set; }

        [SerializeField] private WorkbenchesRegistryScrObj registry;
        
        public List<Workbench> PlacedWorkbenches { get; } = new();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
            registry.Init();
        }

        public WorkbenchDefinitionScrObj Get(string id)
        {
            return registry.Get(id);
        }

        public List<WorkbenchDefinitionScrObj> GetAll()
        {
            return registry.workbenches;
        }
    }
}