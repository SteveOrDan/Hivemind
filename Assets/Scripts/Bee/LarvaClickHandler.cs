using UnityEngine;

// Gestisce il click sulla larva senza aprire menu azioni.
public class LarvaClickHandler : MonoBehaviour
{
    private static Larva currentSelectedLarva;

    [SerializeField] private Larva larva;

    public void OnClicked()
    {
        Larva targetLarva = larva != null ? larva : GetComponentInParent<Larva>();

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
        if (currentSelectedLarva != null)
            currentSelectedLarva.SetSelected(false);

        currentSelectedLarva = null;

        if (BeeInfoPanelManager.Instance != null)
            BeeInfoPanelManager.Instance.HideBeeInfo();
    }

    private static void SelectLarva(Larva larvaToSelect)
    {
        if (larvaToSelect == null)
            return;

        BeeClickHandler.ClearSelection();
        QueenBeeClickHandler.ClearSelection();

        if (currentSelectedLarva != null && currentSelectedLarva != larvaToSelect)
            currentSelectedLarva.SetSelected(false);

        currentSelectedLarva = larvaToSelect;
        currentSelectedLarva.SetSelected(true);

        if (BeeInfoPanelManager.Instance != null)
            BeeInfoPanelManager.Instance.ShowLarvaInfo(currentSelectedLarva);
    }
}
