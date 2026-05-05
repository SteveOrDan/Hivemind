using UnityEngine;

// Gestisce un bottone UI che imposta la velocita globale del tempo di gioco.
public class TimeSpeedButton : MonoBehaviour
{
    // Valore di time scale da applicare quando questo bottone viene cliccato.
    [SerializeField] private int timeScaleValue = 1;

    // Metodo pubblico da collegare all'OnClick del bottone UI.
    // Applica al TimeManager il moltiplicatore configurato su questo componente.
    public void ApplyTimeScale()
    {
        if (TimeManager.Instance == null)
        {
            Debug.LogWarning("TimeManager non presente in scena.");
            return;
        }

        TimeManager.Instance.SetTimeScale(timeScaleValue);
    }
}
