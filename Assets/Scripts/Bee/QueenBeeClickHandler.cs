using Input;
using UnityEngine;

// Gestisce il click sulla regina senza aprire il menu radiale delle azioni.
namespace Bee
{
    public class QueenBeeClickHandler : MonoBehaviour
    {
        // Regina attualmente selezionata dal giocatore.
        private static QueenBee _currentSelectedQueenBee;

        // Riferimento opzionale alla QueenBee associata; se nullo viene cercata sullo stesso oggetto o nei parent.
        [SerializeField] private QueenBee queenBee;

        // Metodo richiamato dall'InputManager quando il raycast 2D colpisce la regina.
        public void OnClicked()
        {
            var targetQueenBee = queenBee != null ? queenBee : GetComponentInParent<QueenBee>();

            if (targetQueenBee == null)
            {
                Debug.LogWarning("QueenBeeClickHandler non ha trovato una QueenBee associata.");
                return;
            }

            SelectQueenBee(targetQueenBee);
            BeeClickHandler.CloseOpenMenu();
        }

        // Deseleziona la regina attualmente attiva e nasconde il pannello informazioni.
        public static void ClearSelection()
        {
            if (_currentSelectedQueenBee != null)
                _currentSelectedQueenBee.SetSelected(false);

            _currentSelectedQueenBee = null;
            
            if (CameraController.Instance != null)
                CameraController.Instance.SetCameraFreeRoaming();

            if (BeeInfoPanelManager.Instance != null)
                BeeInfoPanelManager.Instance.HideBeeInfo();
        }

        // Seleziona la regina e aggiorna il pannello informazioni.
        private static void SelectQueenBee(QueenBee queenBeeToSelect)
        {
            if (queenBeeToSelect == null)
                return;

            BeeClickHandler.ClearSelection();
            LarvaClickHandler.ClearSelection();

            if (_currentSelectedQueenBee != null && _currentSelectedQueenBee != queenBeeToSelect)
                _currentSelectedQueenBee.SetSelected(false);

            _currentSelectedQueenBee = queenBeeToSelect;
            _currentSelectedQueenBee.SetSelected(true);
            
            if (CameraController.Instance != null)
                CameraController.Instance.SetCameraFollowTarget(queenBeeToSelect.transform);

            if (BeeInfoPanelManager.Instance != null)
                BeeInfoPanelManager.Instance.ShowQueenBeeInfo(_currentSelectedQueenBee);
        }
    }
}