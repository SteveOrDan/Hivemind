using Unity.Netcode;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchEditModeManager : NetworkBehaviour, IEditModeManager
    {
        public static WorkbenchEditModeManager Instance { get; private set; }
        
        [HideInInspector] public WorkbenchDefinitionScrObj selectedWorkbench;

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
        }

        public void OnModeActivated()
        {
            // TODO: Implement
        }

        public void OnModeDeactivated()
        {
            // TODO: Implement
        }

        #endregion
    }
}