using Unity.Netcode;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchEditModeManager : NetworkBehaviour, IEditModeManager
    {
        public static WorkbenchEditModeManager Instance { get; private set; }
        
        public WorkbenchDefinitionScrObj selectedWorkbench;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
        }

        #region Edit Mode Manager Interface

        public void OnEditModeEntered()
        {
            // TODO: Implement
        }

        public void OnEditModeExited()
        {
            // TODO: Implement
            ClearPreview();
        }

        public void OnModeActivated()
        {
            // TODO: Implement
        }

        public void OnModeDeactivated()
        {
            // TODO: Implement
            ClearPreview();
        }
        
        private void ClearPreview()
        {
            selectedWorkbench = null;
            // TODO: clear any tilemap highlights / preview sprites once those are added.
        }

        #endregion
    }
}