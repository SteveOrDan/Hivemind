using Input;
using Unity.Netcode;
using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeManager : NetworkBehaviour, IEditModeManager
    {
        public static FurnitureEditModeManager Instance { get; private set; }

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
            InputManager.Instance.SwitchContext(InputContext.FurnitureEditMode);
        }

        public void OnModeDeactivated()
        {
            Debug.Log("Switched out from Furniture edit mode");
        }
        
        #endregion
    }
}