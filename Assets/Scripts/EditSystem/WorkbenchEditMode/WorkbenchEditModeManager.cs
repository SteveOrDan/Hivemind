using Unity.Netcode;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchEditModeManager : NetworkBehaviour, IEditModeManager
    {
        public static WorkbenchEditModeManager Instance { get; private set; }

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
            throw new System.NotImplementedException();
        }

        public void OnEditModeExited()
        {
            throw new System.NotImplementedException();
        }

        public void OnModeActivated()
        {
            throw new System.NotImplementedException();
        }

        public void OnModeDeactivated()
        {
            throw new System.NotImplementedException();
        }

        #endregion
    }
}