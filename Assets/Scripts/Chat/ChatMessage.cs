using TMPro;
using UnityEngine;

namespace Chat
{
    public class ChatMessage : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI messageText;

        public void SetMessage(string message)
        {
            messageText.text = message;
        }
    }
}