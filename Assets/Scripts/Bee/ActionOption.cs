using UnityEngine;

// Gestisce il click di un singolo bottone/azione del menu radiale dell'ape.
public class ActionOption : MonoBehaviour
{
    // Identificatore numerico del bottone, utile per debug e per distinguere le azioni.
    [SerializeField] private int buttonIndex;

    // Metodo richiamabile al click del bottone.
    public void BeeActionClick()
    {
        // Debug.Log($"Bottone #{buttonIndex} cliccato !!!");
    }
}
