using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchesEditModeUIController : MonoBehaviour
    {
        [SerializeField] private WorkbenchUIPrefab workbenchPrefab;
        [SerializeField] private Transform workbenchPanelParent;

        private ObjectPooler<WorkbenchUIPrefab> _pool;

        private void Awake()
        {
            Init();
        }

        private void Init()
        {
            _pool = new ObjectPooler<WorkbenchUIPrefab>(workbenchPrefab, workbenchPanelParent, 5);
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
            WorkbenchUIPrefab furnitureObj = _pool.Get();
            furnitureObj.Init(workbench);
        }
    }
}