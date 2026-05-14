using UnityEngine;

// Gestisce il click sulla larva senza aprire menu azioni.
namespace Bee
{
    public class LarvaClickHandler : MonoBehaviour
    {
        private static Larva _currentSelectedLarva;

        [SerializeField] private Larva larva;

        public void OnClicked()
        {
            var targetLarva = larva != null ? larva : GetComponentInParent<Larva>();

            if (targetLarva == null)
            {
                Debug.LogWarning("LarvaClickHandler non ha trovato una Larva associata.");
                return;
            }

            SelectLarva(targetLarva);
            BeeClickHandler.CloseOpenMenu();
        }

        public static void ClearSelection()
        {
            if (_currentSelectedLarva != null)
                _currentSelectedLarva.SetSelected(false);

            _currentSelectedLarva = null;

            if (BeeInfoPanelManager.Instance != null)
                BeeInfoPanelManager.Instance.HideBeeInfo();
        }

        private static void SelectLarva(Larva larvaToSelect)
        {
            if (larvaToSelect == null)
                return;

            BeeClickHandler.ClearSelection();
            QueenBeeClickHandler.ClearSelection();

            if (_currentSelectedLarva != null && _currentSelectedLarva != larvaToSelect)
                _currentSelectedLarva.SetSelected(false);

            _currentSelectedLarva = larvaToSelect;
            _currentSelectedLarva.SetSelected(true);

            if (BeeInfoPanelManager.Instance != null)
                BeeInfoPanelManager.Instance.ShowLarvaInfo(_currentSelectedLarva);
        }
    }
}