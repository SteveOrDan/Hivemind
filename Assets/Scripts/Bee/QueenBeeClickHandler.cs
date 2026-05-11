using UnityEngine;

// Gestisce il click sulla regina senza aprire il menu radiale delle azioni.
public class QueenBeeClickHandler : MonoBehaviour
{
    // Regina attualmente selezionata dal giocatore.
    private static QueenBee currentSelectedQueenBee;

    // Riferimento opzionale alla QueenBee associata; se nullo viene cercata sullo stesso oggetto o nei parent.
    [SerializeField] private QueenBee queenBee;

    // Metodo richiamato dall'InputManager quando il raycast 2D colpisce la regina.
    public void OnClicked()
    {
        QueenBee targetQueenBee = queenBee != null ? queenBee : GetComponentInParent<QueenBee>();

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
        if (currentSelectedQueenBee != null)
            currentSelectedQueenBee.SetSelected(false);

        currentSelectedQueenBee = null;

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

        if (currentSelectedQueenBee != null && currentSelectedQueenBee != queenBeeToSelect)
            currentSelectedQueenBee.SetSelected(false);

        currentSelectedQueenBee = queenBeeToSelect;
        currentSelectedQueenBee.SetSelected(true);

        if (BeeInfoPanelManager.Instance != null)
            BeeInfoPanelManager.Instance.ShowQueenBeeInfo(currentSelectedQueenBee);
    }
}
