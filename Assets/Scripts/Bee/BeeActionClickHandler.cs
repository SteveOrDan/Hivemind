using UnityEngine;

// Gestisce il click di un singolo esagono/azione senza mischiare l'input nella logica dell'azione.
namespace Bee
{
    public class BeeActionClickHandler : MonoBehaviour
    {
        // Azione da eseguire quando questo bottone viene cliccato.
        [SerializeField] private ActionOption beeAction;

        // Metodo richiamato dall'InputManager quando il raycast 2D colpisce questo bottone.
        public void OnClicked()
        {
            var targetAction = beeAction != null ? beeAction : GetComponentInParent<ActionOption>();

            if (targetAction == null)
            {
                Debug.LogWarning("BeeActionClickHandler non ha trovato una BeeAction associata.");
                return;
            }

            targetAction.BeeActionClick();
        }
    }
}