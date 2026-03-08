using System;
using SaveAndLoad;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI.MainMenu
{
    public class HiveListItem : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI hiveNameLabel;
        [SerializeField] private TextMeshProUGUI createdAtLabel;
        
        [SerializeField] private ButtonEventsHandler selectButton;
        [SerializeField] private ButtonEventsHandler playButton;
        
        [SerializeField] private GameObject selectedHighlight;
        [SerializeField] private GameObject hoverHighlight;
        [SerializeField] private Image playIcon;
        
        public HiveSummary Data { get; private set; }

        private Action<HiveListItem> _onSelected;
        private Action<HiveSummary> _onPlay;

        private void Awake()
        {
            // selectButton.onClick set in Initialise
            selectButton.onHoverEnter.AddListener(() => hoverHighlight.SetActive(true));
            selectButton.onHoverExit.AddListener(() => hoverHighlight.SetActive(false));
            
            // TODO: Implement play functionality
            
            // playButton.onClick set in Initialise
            playButton.onHoverEnter.AddListener(() => playIcon.color = Color.yellow);
            playButton.onHoverExit.AddListener(() => playIcon.color = Color.white);
        }
        
        private void OnDestroy()
        {
            selectButton.onClick.RemoveAllListeners();
            selectButton.onHoverEnter.RemoveAllListeners();
            selectButton.onHoverExit.RemoveAllListeners();
            
            playButton.onClick.RemoveAllListeners();
            playButton.onHoverEnter.RemoveAllListeners();
            playButton.onHoverExit.RemoveAllListeners();
        }

        public void Initialise(HiveSummary data, Action<HiveListItem> onSelected, Action<HiveSummary> onPlay)
        {
            Data = data;
            _onSelected = onSelected;
            _onPlay = onPlay;

            hiveNameLabel.text = data.name;

            if (createdAtLabel != null && DateTime.TryParse(data.createdAt, out DateTime dt))
                createdAtLabel.text = dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt");

            selectButton.onClick.RemoveAllListeners();
            selectButton.onClick.AddListener(() => _onSelected?.Invoke(this));
            
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(() => _onPlay?.Invoke(Data));
        }

        public void SetSelected(bool selected)
        {
            selectedHighlight.SetActive(selected);
        }
    }
}