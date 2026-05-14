using UnityEngine;

// Gestisce un bottone UI che mette in pausa o riprende il gameplay.
namespace Input
{
    public class TimePauseButton : MonoBehaviour
    {
        // Se attivo, il bottone fa toggle pausa/ripresa ad ogni click.
        [SerializeField] private bool togglePause = true;

        // Stato da applicare se non si usa il toggle.
        [SerializeField] private bool pausedState = true;

        public void ApplyPauseState()
        {
            if (TimeManager.Instance == null)
            {
                Debug.LogWarning("TimeManager non presente in scena.");
                return;
            }

            if (togglePause)
                TimeManager.Instance.TogglePause();
            else
                TimeManager.Instance.SetPaused(pausedState);
        }
    }
}