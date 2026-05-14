using UnityEngine;

// Gestisce il click sul GameObject ape senza mischiare la logica di input dentro Bee.
public class BeeClickHandler : MonoBehaviour
{
    // Istanza del menu attualmente aperta nel gioco; condivisa tra tutte le api.
    private static GameObject currentOpenMenu;

    // Ape attualmente selezionata dal giocatore.
    private static Bee currentSelectedBee;

    public static Bee CurrentSelectedBee => currentSelectedBee;
    public static GameObject CurrentOpenMenu => currentOpenMenu;

    // Riferimento opzionale alla Bee associata; se nullo viene cercata sullo stesso oggetto o nei parent.
    [SerializeField] private Bee bee;

    // Prefab del menu radiale delle azioni dell'ape, assegnabile da Inspector.
    [SerializeField] private GameObject beeActionMenuPrefab;

    // Metodo richiamato dall'InputManager quando il raycast 2D colpisce questa ape.
    public void OnClicked()
    {
        Bee targetBee = bee != null ? bee : GetComponentInParent<Bee>();

        // Debug.Log("Ape cliccata !!!");

        if (targetBee == null)
        {
            Debug.LogWarning("BeeClickHandler non ha trovato una Bee associata.");
            return;
        }

        SelectBee(targetBee);

        if (beeActionMenuPrefab == null)
        {
            Debug.LogWarning("BeeActionMenu prefab non assegnato al BeeClickHandler.");
            return;
        }
        CloseOpenMenu();

        GameObject actionMenuInstance = Instantiate(beeActionMenuPrefab, targetBee.transform);
        actionMenuInstance.transform.localPosition = Vector3.zero;
        actionMenuInstance.transform.localRotation = Quaternion.identity;
        actionMenuInstance.transform.localScale = Vector3.one * 3f;

        Animator actionMenuAnimator = actionMenuInstance.GetComponent<Animator>();
        if (actionMenuAnimator != null)
        {
            actionMenuAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            actionMenuAnimator.Update(0f);
        }

        currentOpenMenu = actionMenuInstance;
    }

    // Chiude il menu azioni attualmente aperto, se presente.
    public static void CloseOpenMenu()
    {
        if (currentOpenMenu == null)
            return;

        Destroy(currentOpenMenu);
        currentOpenMenu = null;
    }

    // Deseleziona l'ape attualmente attiva e nasconde il pannello informazioni.
    public static void ClearSelection()
    {
        if (currentSelectedBee != null)
            currentSelectedBee.SetSelected(false);

        currentSelectedBee = null;

        if (global::Input.CameraController.Instance != null)
            global::Input.CameraController.Instance.SetCameraFreeRoaming();

        if (BeeInfoPanelManager.Instance != null)
            BeeInfoPanelManager.Instance.HideBeeInfo();
    }

    // Seleziona una nuova ape, deselezionando l'eventuale precedente,
    // e aggiorna il pannello informazioni mostrato nella UI.
    private static void SelectBee(Bee beeToSelect)
    {
        if (beeToSelect == null)
            return;

        LarvaClickHandler.ClearSelection();

        if (currentSelectedBee != null && currentSelectedBee != beeToSelect)
            currentSelectedBee.SetSelected(false);

        currentSelectedBee = beeToSelect;
        currentSelectedBee.SetSelected(true);

        if (global::Input.CameraController.Instance != null)
            global::Input.CameraController.Instance.SetCameraFollowTarget(currentSelectedBee.transform);

        if (BeeInfoPanelManager.Instance != null)
            BeeInfoPanelManager.Instance.ShowBeeInfo(currentSelectedBee);
    }
}




