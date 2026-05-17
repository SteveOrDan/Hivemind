using UnityEngine;

// Gestisce un bottone UI che imposta la velocita globale del tempo di gioco.
//
// Comportamento:
//   - Click su un bottone velocita (es. 2x): chiede a TimeManager di settare la
//     timeScale a quel valore. NON modifica lo stato di pausa.
//   - Click sulla stessa velocita gia attiva: torna a 1x (toggle).
//   - In multiplayer: TimeManager instrada la richiesta al server via ServerRpc,
//     quindi tutti i client si allineano.
//
// Importante: cliccare una velocita mentre il gioco e in pausa NON fa ripartire
// il gioco. La velocita viene salvata, e diventera effettiva al primo unpause.
namespace Input
{
    public class TimeSpeedButton : MonoBehaviour
    {
        // Valore di time scale da applicare quando questo bottone viene cliccato.
        [SerializeField] private int timeScaleValue = 1;

        // Metodo pubblico da collegare all'OnClick del bottone UI.
        public void ApplyTimeScale()
        {
            if (TimeManager.Instance == null)
            {
                Debug.LogWarning("TimeManager non presente in scena.");
                return;
            }

            // Ricliccando la stessa velocita si torna alla velocita normale.
            if (TimeManager.Instance.CurrentTimeScale == timeScaleValue)
            {
                TimeManager.Instance.SetTimeScale(1);
                return;
            }

            TimeManager.Instance.SetTimeScale(timeScaleValue);
            // NB: NON modifichiamo lo stato di pausa qui. Se il gioco e in pausa,
            // la velocita scelta resta memorizzata e diventera effettiva al primo
            // unpause. Questo evita che cliccare 2x/3x mentre si e in pausa faccia
            // partire il gioco a sorpresa.
        }
    }
}