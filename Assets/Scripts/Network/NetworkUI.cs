using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Network
{
    public class NetworkUI : MonoBehaviour
    {
        [SerializeField] private Button hostButton;
        [SerializeField] private Button clientButton;

        private void Awake()
        {
            hostButton.onClick.AddListener(StartHost);
            clientButton.onClick.AddListener(StartClient);
        }

        private void StartHost()
        {
            Debug.Log("Starting Host...");
            NetworkManager.Singleton.StartHost();
            Debug.Log("Host Started");
        }

        private void StartClient()
        {
            Debug.Log("Starting Client...");
            NetworkManager.Singleton.StartClient();
            Debug.Log("Client Started");
        }
    }
}