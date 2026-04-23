using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeUIController : MonoBehaviour
    {
        [SerializeField] private FurnitureUIPrefab furniturePrefab;
        [SerializeField] private Transform furniturePanelParent;

        private ObjectPooler<FurnitureUIPrefab> _pool;

        private void Awake()
        {
            Init();
        }

        private void Init()
        {
            _pool = new ObjectPooler<FurnitureUIPrefab>(furniturePrefab, furniturePanelParent, 5);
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
            FurnitureUIPrefab furnitureObj = _pool.Get();
            furnitureObj.Init(furniture);
        }
    }
}