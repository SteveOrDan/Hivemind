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

        private void Init()
        {
            _pool = new ObjectPooler<WorkbenchUISlotPrefab>(workbenchSlotPrefab, workbenchPanelParent, 5);
        }

        private void Start()
        {
            SetUpAllRegistry();
        }

        private void SetUpAllRegistry()
        {
            foreach (var workbench in WorkbenchesRegistry.Instance.GetAll())
            {
                AddFurniture(workbench);
            }
        }

        public void AddFurniture(WorkbenchDefinitionScrObj workbench)
        {
            WorkbenchUISlotPrefab furnitureObj = _pool.Get();
            furnitureObj.Init(workbench);
        }
    }
}