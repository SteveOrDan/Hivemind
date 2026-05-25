using Input;
using UnityEngine;

// Gestisce il click sul GameObject ape senza mischiare la logica di input dentro Bee.
namespace Bee
{
    public class BeeClickHandler : MonoBehaviour
    {
        // Istanza del menu attualmente aperta nel gioco; condivisa tra tutte le api.

        // Ape attualmente selezionata dal giocatore.

        // Riferimento opzionale alla Bee associata; se nullo viene cercata sullo stesso oggetto o nei parent.
        [SerializeField] private Bee bee;

        // Prefab del menu radiale delle azioni dell'ape, assegnabile da Inspector.
        [SerializeField] private GameObject beeActionMenuPrefab;

        public static Bee CurrentSelectedBee { get; private set; }

        public static GameObject CurrentOpenMenu { get; private set; }

        // Metodo richiamato dall'InputManager quando il raycast 2D colpisce questa ape.
        public void OnClicked()
        {
            var targetBee = bee != null ? bee : GetComponentInParent<Bee>();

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

            var actionMenuInstance = Instantiate(beeActionMenuPrefab, targetBee.transform);
            actionMenuInstance.transform.localPosition = Vector3.zero;
            actionMenuInstance.transform.localRotation = Quaternion.identity;
            actionMenuInstance.transform.localScale = Vector3.one * 3f;

            var actionMenuAnimator = actionMenuInstance.GetComponent<Animator>();
            if (actionMenuAnimator != null)
            {
                actionMenuAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
                actionMenuAnimator.Update(0f);
            }

            CurrentOpenMenu = actionMenuInstance;
        }

        // Chiude il menu azioni attualmente aperto, se presente.
        public static void CloseOpenMenu()
        {
            if (CurrentOpenMenu == null)
                return;

            Destroy(CurrentOpenMenu);
            CurrentOpenMenu = null;
        }

        // Deseleziona l'ape attualmente attiva e nasconde il pannello informazioni.
        public static void ClearSelection()
        {
            if (CurrentSelectedBee != null)
                CurrentSelectedBee.SetSelected(false);

            CurrentSelectedBee = null;

            if (CameraController.Instance != null)
                CameraController.Instance.SetCameraFreeRoaming();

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

            if (CurrentSelectedBee != null && CurrentSelectedBee != beeToSelect)
                CurrentSelectedBee.SetSelected(false);

            CurrentSelectedBee = beeToSelect;
            CurrentSelectedBee.SetSelected(true);

            if (CameraController.Instance != null)
                CameraController.Instance.SetCameraFollowTarget(CurrentSelectedBee.transform);

            if (BeeInfoPanelManager.Instance != null)
                BeeInfoPanelManager.Instance.ShowBeeInfo(CurrentSelectedBee);
        }
    }
}
