using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeUIController : MonoBehaviour
    {
        [SerializeField] private FurnitureUISlotPrefab furnitureSlotPrefab;
        [SerializeField] private Transform furniturePanelParent;

        private ObjectPooler<FurnitureUISlotPrefab> _pool;

        private void Awake()
        {
            Init();
        }

        private void Init()
        {
            _pool = new ObjectPooler<FurnitureUISlotPrefab>(furnitureSlotPrefab, furniturePanelParent, 5);
        }

        private void Start()
        {
            SetUpAllRegistry();
        }

        private void SetUpAllRegistry()
        {
            foreach (var furniture in FurnitureRegistry.Instance.GetAll())
            {
                AddFurniture(furniture);
            }
        }

        public void AddFurniture(FurnitureDefinitionScrObj furniture)
        {
            FurnitureUISlotPrefab furnitureObj = _pool.Get();
            furnitureObj.Init(furniture);
        }
    }
}