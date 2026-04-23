using UnityEngine;
using UnityEngine.UI;

namespace EditSystem
{
    public class SimpleEditModeUIController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject commonPanel;
        [Space]
        [SerializeField] private GameObject cellPanel;
        [SerializeField] private GameObject furniturePanel;
        [SerializeField] private GameObject workbenchPanel;
        
        [Header("Buttons")]
        [SerializeField] private Button cellEditModeButton;
        [SerializeField] private Button furnitureEditModeButton;
        [SerializeField] private Button workbenchEditModeButton;
        [Space]
        [SerializeField] private Button exitEditModeButton;

        private GameObject _activeSectionPanel;

        private void Awake()
        {
            cellEditModeButton.onClick.AddListener(() => OnSwitchMode(EditMode.Cell));
            furnitureEditModeButton.onClick.AddListener(() => OnSwitchMode(EditMode.Furniture));
            workbenchEditModeButton.onClick.AddListener(() => OnSwitchMode(EditMode.Workbench));
            exitEditModeButton.onClick.AddListener(OnExitEditMode);
        }

        private void OnDestroy()
        {
            cellEditModeButton.onClick.RemoveListener(() => OnSwitchMode(EditMode.Cell));
            furnitureEditModeButton.onClick.RemoveListener(() => OnSwitchMode(EditMode.Furniture));
            workbenchEditModeButton.onClick.RemoveListener(() => OnSwitchMode(EditMode.Workbench));
            exitEditModeButton.onClick.RemoveListener(OnExitEditMode);
        }

        public void OnEnterEditMode(EditMode mode)
        {
            commonPanel.SetActive(true);
            DisableAllPanels();
            SetActiveSection(mode);
        }

        public void OnExitEditMode()
        {
            if (_activeSectionPanel != null)
                _activeSectionPanel.SetActive(false);

            commonPanel.SetActive(false);

            _activeSectionPanel = null;
        }

        public void OnSwitchMode(EditMode mode)
        {
            if (_activeSectionPanel != null)
                _activeSectionPanel.SetActive(false);

            SetActiveSection(mode);
            
            EditingSystemInputHandler.Instance.ActivateMode(mode);
        }

        private void SetActiveSection(EditMode mode)
        {
            _activeSectionPanel = GetPanel(mode);

            if (_activeSectionPanel != null)
                _activeSectionPanel.SetActive(true);
        }

        private void DisableAllPanels()
        {
            cellPanel.SetActive(false);
            furniturePanel.SetActive(false);
            workbenchPanel.SetActive(false);
        }

        private GameObject GetPanel(EditMode mode) => mode switch
        {
            EditMode.Cell => cellPanel,
            EditMode.Furniture => furniturePanel,
            EditMode.Workbench => workbenchPanel,
            _ => null
        };
    }
}