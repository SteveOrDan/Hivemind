using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu.Screens
{
    public class HiveEditScreen : ScreenUI
    {
        [Header("Input fields")]
        [SerializeField] private TMP_InputField hiveNameInput;

        [Header("Buttons")]
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;
        
        private void Awake()
        {
            confirmButton.onClick.AddListener(OnConfirm);
            cancelButton.onClick.AddListener(OnCancel);
        }

        private void OnDestroy()
        {
            confirmButton.onClick.RemoveListener(OnConfirm);
            cancelButton.onClick.RemoveListener(OnCancel);
        }

        public override void Open()
        {
            base.Open();
            
            hiveNameInput.text = string.Empty;
        }

        private void OnConfirm()
        {
            string hiveName = hiveNameInput.text.Trim();

            if (string.IsNullOrEmpty(hiveName))
            {
                Debug.LogWarning("[HiveFormScreen] Hive name cannot be empty.");
                
                return;
            }

            // TODO: Update the existing hive data with the new name and save it

            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }

        private void OnCancel()
        {
            MainMenuUIManager.Instance.ShowHiveSelectionScreen();
        }
    }
}