using UnityEngine;

// Gestisce il click sul GameObject ape senza mischiare la logica di input dentro Bee.
public class BeeClickHandler : MonoBehaviour
{
    // Istanza del menu attualmente aperta nel gioco; condivisa tra tutte le api.
    private static GameObject currentOpenMenu;

    // Riferimento opzionale alla Bee associata; se nullo viene cercata sullo stesso oggetto o nei parent.
    [SerializeField] private Bee bee;

    // Prefab del menu radiale delle azioni dell'ape, assegnabile da Inspector.
    [SerializeField] private GameObject beeActionMenuPrefab;

    // Metodo richiamato dall'InputManager quando il raycast 2D colpisce questa ape.
    public void OnClicked()
    {
        Bee targetBee = bee != null ? bee : GetComponentInParent<Bee>();

        Debug.Log("Ape cliccata !!!");

        if (targetBee == null)
        {
            Debug.LogWarning("BeeClickHandler non ha trovato una Bee associata.");
            return;
        }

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
}
