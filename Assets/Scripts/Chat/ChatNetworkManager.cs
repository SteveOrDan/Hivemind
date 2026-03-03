using Unity.Netcode;
using UnityEngine.Events;

namespace Chat
{
    public class ChatNetworkManager : NetworkBehaviour
    {
        public readonly UnityEvent<string> OnMessageReceived = new();

        public bool IsConnected => NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsHost;

        public void Send(string formattedMessage)
        {
            SendMessage_ServerRpc(formattedMessage);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SendMessage_ServerRpc(string message)
        {
            ReceiveMessage_ClientRpc(message);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void ReceiveMessage_ClientRpc(string message)
        {
            OnMessageReceived?.Invoke(message);
        }
    }
}