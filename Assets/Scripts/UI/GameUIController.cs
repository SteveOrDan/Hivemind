using UnityEngine;

namespace UI
{
    public class GameUIController : MonoBehaviour
    {
        public static GameUIController Instance { get; private set; }
        
        [SerializeField] private GameObject gameUI;
        [SerializeField] private GameObject editModeUI;
        [SerializeField] private GameObject chatUI;
        [SerializeField] private GameObject networkUI;
        
        public GameObject GameUI => gameUI;
        public GameObject EditModeUI => editModeUI;
        public GameObject ChatUI => chatUI;
        public GameObject NetworkUI => networkUI;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
            DisableAll();
        }

        private void Start()
        {
            HiveLoader.Instance.onHivesLoaded.AddListener(_ => OnHiveLoaded());
        }

        private void OnDisable()
        {
            HiveLoader.Instance.onHivesLoaded.RemoveListener(_ => OnHiveLoaded());
        }

        private void OnHiveLoaded()
        {
            DisableAll();
            gameUI.SetActive(true);
            networkUI.SetActive(true);
        }

        private void DisableAll()
        {
            gameUI.SetActive(false);
            chatUI.SetActive(false);
            networkUI.SetActive(false);
        }
        
        public void OpenGameUI()
        {
            DisableAll();
            gameUI.SetActive(true);
        }

        public void OpenChatUI()
        {
            DisableAll();
            chatUI.SetActive(true);
        }

        public void OpenNetworkUI()
        {
            DisableAll();
            networkUI.SetActive(true);
        }
        
        public void OpenEditModeUI()
        {
            gameUI.SetActive(false);
            editModeUI.SetActive(true);

        }
    }
}