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
        private Action<HiveSummary> _onPlay;

        private Action<HiveListItem> _onSelected;

        public HiveSummary Data { get; private set; }

        private void Awake()
        {
            // selectButton.onClick set in Initialise
            selectButton.onHoverEnter.AddListener(() => hoverHighlight.SetActive(true));
            selectButton.onHoverExit.AddListener(() => hoverHighlight.SetActive(false));

            // TODO: Implement play functionality

            // playButton.onClick set in Initialise
            playButton.onHoverEnter.AddListener(() => playIcon.color = new Color(255, 184, 37));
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

            if (createdAtLabel != null && DateTime.TryParse(data.createdAt, out var dt))
                createdAtLabel.text = dt.ToLocalTime().ToString("dd MMM yyyy, hh:mm tt");

            selectButton.onClick.RemoveAllListeners();
            selectButton.onClick.AddListener(() => _onSelected?.Invoke(this));

            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(() => _onPlay?.Invoke(Data));
        }

        public void SetDeleteWarning(bool show)
        {
            hiveNameLabel.text = show ? "Click delete again to confirm" : Data.name;
        }

        public void SetSelected(bool selected)
        {
            selectedHighlight.SetActive(selected);
        }
    }
}