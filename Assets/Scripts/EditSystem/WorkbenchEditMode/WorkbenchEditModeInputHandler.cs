using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchEditModeInputHandler : MonoBehaviour
    {
        public static WorkbenchEditModeInputHandler Instance { get; private set; }
        
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
        }
        
        private void Update()
        {
            // TODO: Implement - Handle mouse movement (hovering on cells)
            if (EditingSystemInputHandler.Instance == null) return;
            if (!EditingSystemInputHandler.Instance.InWorkBenchEditMode || 
                !EditingSystemInputHandler.Instance.InEditMode) return;
        }
    }
}