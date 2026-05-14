using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchesEditModeUIController : MonoBehaviour
    {
        [SerializeField] private WorkbenchUISlotPrefab workbenchSlotPrefab;
        [SerializeField] private Transform workbenchPanelParent;

        private ObjectPooler<WorkbenchUISlotPrefab> _pool;

        private void Awake()
        {
            Init();
        }

        private void Start()
        {
            SetUpAllRegistry();
        }

        private void Init()
        {
            _pool = new ObjectPooler<WorkbenchUISlotPrefab>(workbenchSlotPrefab, workbenchPanelParent, 5);
        }

        private void SetUpAllRegistry()
        {
            foreach (var workbench in WorkbenchesRegistry.Instance.GetAll()) AddFurniture(workbench);
        }

        public void AddFurniture(WorkbenchDefinitionScrObj workbench)
        {
            var furnitureObj = _pool.Get();
            furnitureObj.Init(workbench);
        }
    }
}