using UnityEngine;
using UnityEngine.UI;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureUISlotPrefab : MonoBehaviour
    {
        [SerializeField] private Button selectButton;
        [SerializeField] private Image icon;
        
        private FurnitureDefinitionScrObj _furnitureDefinitionScrObj;

        public void Init(FurnitureDefinitionScrObj furnitureDefinitionScrObj)
        {
            _furnitureDefinitionScrObj = furnitureDefinitionScrObj;
            
            icon.sprite = furnitureDefinitionScrObj.sprite;
            
            selectButton.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            FurnitureEditModeManager.Instance.selectedFurniture = _furnitureDefinitionScrObj;
        }
    }
}