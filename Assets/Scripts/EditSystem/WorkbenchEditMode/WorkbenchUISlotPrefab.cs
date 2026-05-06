using UnityEngine;
using UnityEngine.UI;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchUISlotPrefab : MonoBehaviour
    {
        [SerializeField] private Button selectButton;
        [SerializeField] private Image icon;
        
        private WorkbenchDefinitionScrObj _workbenchDefinition;

        public void Init(WorkbenchDefinitionScrObj workbenchDefinition)
        {
            _workbenchDefinition = workbenchDefinition;
            
            icon.sprite = workbenchDefinition.sprite;
            
            selectButton.onClick.AddListener(OnClick);
        }

        private void OnClick()
        {
            WorkbenchEditModeManager.Instance.selectedWorkbench = _workbenchDefinition;
        }
    }
}