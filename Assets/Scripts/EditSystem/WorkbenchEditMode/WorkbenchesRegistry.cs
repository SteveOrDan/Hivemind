using System.Collections.Generic;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchesRegistry : MonoBehaviour
    {
        private static readonly Vector3 FirstDebugWorkbenchSpawnPosition = new Vector3(-1.4f, 2.2f, 0f);
        private static readonly Vector3 SecondDebugWorkbenchSpawnPosition = new Vector3(2.2f, -1.2f, 0f);

        public static WorkbenchesRegistry Instance { get; private set; }

        [SerializeField] private WorkbenchesRegistryScrObj registry;
        [Header("Debug Spawn")]
        [SerializeField] private bool debugSpawnTwoWorkbenches;
        [SerializeField] private Workbench debugWorkbenchPrefab;
        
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

        private void Start()
        {
            TrySpawnDebugWorkbenches();
        }

        public WorkbenchDefinitionScrObj Get(string id)
        {
            return registry.Get(id);
        }

        public List<WorkbenchDefinitionScrObj> GetAll()
        {
            return registry.workbenches;
        }

        private void TrySpawnDebugWorkbenches()
        {
            if (!debugSpawnTwoWorkbenches)
                return;

            if (debugWorkbenchPrefab == null)
            {
                Debug.LogWarning("[WorkbenchesRegistry] Debug spawn attivo ma manca il prefab della workbench.");
                return;
            }

            if (PlacedWorkbenches.Count > 0)
                return;

            WorkbenchDefinitionScrObj debugWorkbenchDefinition = GetDefaultDebugWorkbenchDefinition();
            if (debugWorkbenchDefinition == null)
            {
                Debug.LogWarning("[WorkbenchesRegistry] Debug spawn attivo ma il registry non contiene workbench disponibili.");
                return;
            }

            SpawnDebugWorkbenchAt(debugWorkbenchDefinition, FirstDebugWorkbenchSpawnPosition);
            SpawnDebugWorkbenchAt(debugWorkbenchDefinition, SecondDebugWorkbenchSpawnPosition);
        }

        private WorkbenchDefinitionScrObj GetDefaultDebugWorkbenchDefinition()
        {
            List<WorkbenchDefinitionScrObj> workbenchDefinitions = GetAll();
            if (workbenchDefinitions == null || workbenchDefinitions.Count == 0)
                return null;

            return workbenchDefinitions[0];
        }

        private void SpawnDebugWorkbenchAt(WorkbenchDefinitionScrObj workbenchDefinition, Vector3 worldPosition)
        {
            Workbench workbenchInstance = Instantiate(debugWorkbenchPrefab, transform);

            workbenchInstance.Init(
                workbenchDefinition,
                worldPosition,
                0,
                false,
                workbenchDefinition.sprite
            );
        }
    }
}
