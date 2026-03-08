using Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;

namespace Chat
{
    public class ChatNetworkManager : NetworkBehaviour
    {
        public readonly UnityEvent<string> OnMessageReceived = new();
        
        [SerializeField] private ConnectionHandshake handshake;

        public bool IsConnected => NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsHost;

        public void Send(string formattedMessage)
        {
            SendMessage_ServerRpc(formattedMessage);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SendMessage_ServerRpc(string message, RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;

            if (!handshake.IsClientAccepted(senderId))
            {
                Debug.LogWarning($"[Chat] Blocked message from pending client {senderId}");
                return;
            }
            
            RpcParams targetParams = RpcTarget.Group(handshake.AcceptedClients, RpcTargetUse.Temp);

            ReceiveMessage_ClientRpc(message, targetParams);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void ReceiveMessage_ClientRpc(string message, RpcParams rpcParams = default)
        {
            OnMessageReceived?.Invoke(message);
        }
    }
}