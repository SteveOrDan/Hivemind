using Unity.Netcode;

namespace EditSystem.FurnitureEditMode
{
    public class FurnitureEditModeManager : NetworkBehaviour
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

        public void EnterFurnitureMode()
        {
            
        }

        public void ExitFurnitureMode()
        {
            
        }
        
        public void TryPlaceFurniture()
        {
            
        }
    }
}