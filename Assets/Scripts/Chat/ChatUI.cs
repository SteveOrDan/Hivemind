using Console;
using Console.Database;
using Console.Output;
using TMPro;
using Unity.Netcode;
using UnityEngine;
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

        [Header("Settings")]
        [SerializeField] private KeyCode toggleKey = KeyCode.Alpha0;

        [Header("Output Colors")]
        [SerializeField] private Color colorInput = new(0.8f, 0.8f, 0.8f);
        [SerializeField] private Color colorInfo = Color.white;
        [SerializeField] private Color colorSuccess = new(0.4f, 1f, 0.4f);
        [SerializeField] private Color colorError = new(1f, 0.4f, 0.4f);
        [SerializeField] private Color colorSystem = new(0.6f, 0.8f, 1f);
        
        private ConsoleController _controller;
        private bool _isOpen;
        
        private void Awake()
        {
            _controller = new ConsoleController(database);
            _controller.OnOutput.AddListener(OnConsoleOutput);
            _controller.OnClear.AddListener(ClearFeed);

            chatNetworkManager.OnMessageReceived.AddListener(AppendRaw);
            
            chatRoot.SetActive(false);
        }
        
        private void OnDisable()
        {
            _controller.OnOutput.RemoveListener(OnConsoleOutput);
            _controller.OnClear.RemoveListener(ClearFeed);
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey))
            {
                Toggle();
                return;
            }
            
            if (!_isOpen)
            {
                return;
            }
            
            if (Input.GetKeyDown(KeyCode.Return))
            {
                HandleSubmit();
                return;
            }

            // History navigation
            if (Input.GetKeyDown(KeyCode.UpArrow))
            {
                chatInputField.text = _controller.History.NavigateUp();
                MoveCaretToEnd();
            }
            else if (Input.GetKeyDown(KeyCode.DownArrow))
            {
                chatInputField.text = _controller.History.NavigateDown();
                MoveCaretToEnd();
            }
        }
        
        private void HandleSubmit()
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

        private void Toggle()
        {
            _isOpen = !_isOpen;
            chatRoot.SetActive(_isOpen);

            if (_isOpen)
            {
                chatInputField.ActivateInputField();
                chatInputField.Select();
            }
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
        
        // ==========================================================
        // Autocomplete Logic
        // ==========================================================
        
        public void OnInputChanged()
        {
            // TODO: Fix for autocomplete, when writing something check for possible completions
            
            // var value = inputField.text;
            //
            // if (string.IsNullOrEmpty(value))
            // {
            //     HideAutocomplete();
            //     return;
            // }
        }
    }
}
