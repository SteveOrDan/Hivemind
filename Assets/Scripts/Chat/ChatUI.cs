using Console;
using Console.Database;
using Console.Output;
using Input;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Chat
{
    public class ChatUI : NetworkBehaviour
    {
        public string playerName = "Player";
        
        [Header("Chat")]
        [SerializeField] private GameObject chatRoot;
        [SerializeField] private Transform chatContent;
        [SerializeField] private ScrollRect chatScroll;
        [SerializeField] private TMP_InputField chatInputField;
        [SerializeField] private ChatMessage chatMessagePrefab;
        
        [Header("Chat Network")]
        [SerializeField] private ChatNetworkManager chatNetworkManager;
        
        [Header("Commands DB")]
        [SerializeField] private CommandDatabaseScrObj database;

        [Header("Output Colors")]
        [SerializeField] private Color colorInput = new(0.8f, 0.8f, 0.8f);
        [SerializeField] private Color colorInfo = Color.white;
        [SerializeField] private Color colorSuccess = new(0.4f, 1f, 0.4f);
        [SerializeField] private Color colorError = new(1f, 0.4f, 0.4f);
        [SerializeField] private Color colorSystem = new(0.6f, 0.8f, 1f);
        
        private ConsoleController _controller;

        private PlayerInputActions.ChatActions _chatInput; 
        private PlayerInputActions.DefaultActions _defaultInput; 
        
        private void Awake()
        {
            _controller = new ConsoleController(database);

            chatNetworkManager.OnMessageReceived.AddListener(AppendRaw);
            
            chatRoot.SetActive(false);
        }
        
        private void OnEnable()
        {
            _chatInput = InputManager.Instance.Chat;
            _defaultInput = InputManager.Instance.Default;
            
            _chatInput.SubmitMessage.performed += HandleSubmit;
            _chatInput.CloseChat.performed += CloseChat;
            _chatInput.HistoryUp.performed += OnHistoryUp;
            _chatInput.HistoryDown.performed += OnHistoryDown;
            
            _defaultInput.OpenChat.performed += OpenChat;
            
            // Subscribe to console events
            _controller.OnOutput.AddListener(OnConsoleOutput);
            _controller.OnClear.AddListener(ClearFeed);
        }

        private void OnDisable()
        {
            _chatInput.SubmitMessage.performed -= HandleSubmit;
            _chatInput.CloseChat.performed -= CloseChat;
            _chatInput.HistoryUp.performed -= OnHistoryUp;
            _chatInput.HistoryDown.performed -= OnHistoryDown;
            
            _defaultInput.OpenChat.performed -= OpenChat;
            
            // Unsubscribe from console events
            _controller.OnOutput.RemoveListener(OnConsoleOutput);
            _controller.OnClear.RemoveListener(ClearFeed);
        }
        
        private void OnHistoryUp(InputAction.CallbackContext ctx)
        {
            chatInputField.text = _controller.History.NavigateUp();
            MoveCaretToEnd();
        }
        
        private void OnHistoryDown(InputAction.CallbackContext ctx)
        {
            chatInputField.text = _controller.History.NavigateDown();
            MoveCaretToEnd();
        }
        
        private void HandleSubmit(InputAction.CallbackContext ctx)
        {
            var input = chatInputField.text;

            if (string.IsNullOrEmpty(input)) return;

            if (input.StartsWith("/"))
            {
                SubmitCommand(input);
            }
            else
            {
                SendChatMessage(input);
            }
        }
        
        private void SubmitCommand(string input)
        {
            _controller.Submit(input);
            _controller.History.ResetNavigation();
            
            chatInputField.text = "";
            chatInputField.ActivateInputField();
        }

        private void SendChatMessage(string message)
        {
            chatInputField.text = "";
            
            _controller.History.Add(message);
            _controller.History.ResetNavigation();

            if (!chatNetworkManager.IsConnected)
            {
                AppendRaw(ColorizeText("> [ERROR]: Not Connected", colorError));
                return;
            }

            string formatted = $"> <b>[{playerName}]</b>: {message}";
            chatNetworkManager.Send(formatted);
        }
        
        private void OnConsoleOutput(ConsoleOutputData outputData)
        {
            AppendRaw(ColorizeText(outputData.Text, ResolveColor(outputData.Type)));
        }
        
        private void AppendRaw(string message)
        {
            ChatMessage newMessage = Instantiate(chatMessagePrefab, chatContent);
            newMessage.SetMessage(message);

            Canvas.ForceUpdateCanvases();
            chatScroll.verticalNormalizedPosition = 0f;
        }
        
        private void ClearFeed()
        {
            // TODO: Replace with object pooling
            foreach (Transform child in chatContent)
            {
                Destroy(child.gameObject);
            }
        }
        
        // ==========================================================
        // Helpers
        // ==========================================================

        private void OpenChat(InputAction.CallbackContext ctx)
        {
            chatRoot.SetActive(true);

            chatInputField.ActivateInputField();
            chatInputField.Select();
            
            InputManager.Instance.Default.Disable();
            InputManager.Instance.Chat.Enable();
        }

        private void CloseChat(InputAction.CallbackContext ctx)
        {
            chatRoot.SetActive(false);
            
            InputManager.Instance.Default.Enable();
            InputManager.Instance.Chat.Disable();
        }

        private void MoveCaretToEnd()
        {
            chatInputField.caretPosition = chatInputField.text.Length;
            chatInputField.stringPosition = chatInputField.text.Length;
        }

        private string ColorizeText(string text, Color color) =>
            $"<color=#{ColorUtility.ToHtmlStringRGBA(color)}>{text}</color>";

        private Color ResolveColor(ConsoleOutputType type) => type switch
        {
            ConsoleOutputType.Input => colorInput,
            ConsoleOutputType.Info => colorInfo,
            ConsoleOutputType.Success => colorSuccess,
            ConsoleOutputType.Error => colorError,
            ConsoleOutputType.System => colorSystem,
            _ => colorInfo
        };
    }
}
