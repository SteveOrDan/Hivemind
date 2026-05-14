using Input;
using UnityEngine;

// Gestisce il click di un singolo bottone/azione del menu radiale dell'ape.
namespace Bee
{
    public class ActionOption : MonoBehaviour
    {
        [SerializeField] private int buttonIndex;

        public void BeeActionClick()
        {
            Debug.Log($"[Azione Ape] Opzione #{buttonIndex} cliccata.");

            // Il bottone in alto a sinistra apre la selezione di una workbench:
            // l'ape selezionata aspetta il click successivo sulla workbench desiderata.
            if (buttonIndex == 1)
            {
                Debug.Log("MI HAI CLICCATO !!!!");

                var selectedBee = BeeClickHandler.CurrentSelectedBee;
                if (selectedBee == null)
                {
                    Debug.LogWarning("[ActionOption] Nessuna ape selezionata per l'assegnazione alla workbench.");
                    return;
                }

                InputManager.Instance.BeginWorkbenchSelection(selectedBee);
            }
        }
    }
}