using UnityEngine;

// Gestisce un bottone UI che imposta la velocita globale del tempo di gioco.
namespace Input
{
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

            // Se il gioco e in pausa, un bottone velocita lo fa ripartire
            // direttamente alla velocita scelta.
            if (TimeManager.Instance.IsPaused)
            {
                TimeManager.Instance.SetPaused(false);
                TimeManager.Instance.SetTimeScale(timeScaleValue);
                return;
            }

            // Ricliccando la stessa velocita si torna alla velocita normale.
            if (TimeManager.Instance.CurrentTimeScale == timeScaleValue)
            {
                TimeManager.Instance.SetTimeScale(1);
                return;
            }

            TimeManager.Instance.SetTimeScale(timeScaleValue);
        }
    }
}