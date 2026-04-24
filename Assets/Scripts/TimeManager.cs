using UnityEngine;

// Gestisce il tempo globale del gioco e invia un tick a tutti i sistemi che ne hanno bisogno.
public class TimeManager : MonoBehaviour
{
    // Numero di tick che compongono una giornata completa in-game.
    private const int TicksPerDay = 24;

    // Singleton globale per permettere agli altri script di accedere facilmente al tempo di gioco.
    public static TimeManager Instance { get; private set; }

    // Evento lanciato ogni volta che passa un tick.
    public event System.Action<int> OnTickPassed;

    // Numero di secondi reali necessari per far avanzare di un tick il tempo di gioco.
    [SerializeField] private float realSecondsPerTick = 60f;

    // Giorno corrente in-game, utile per UI e logica di gioco.
    private int days = 1;

    // Accumulatore di tempo reale usato per capire quando emettere il prossimo tick.
    private float timer;

    // Numero totale di tick trascorsi dall'inizio della partita.
    private int totalTicks;

    // Restituisce il numero totale di tick trascorsi.
    public int TotalTicks => totalTicks;

    // Restituisce il giorno corrente in-game.
    public int CurrentDay => days;

    // Restituisce il tick corrente all'interno della giornata attuale.
    public int TickOfDay => totalTicks % TicksPerDay;

    // Registra questa istanza come singleton del TimeManager.
    private void Awake()
    {
        Instance = this;
    }

    // Avanza il tempo globale, aggiorna il conteggio dei giorni e notifica i listener ad ogni tick.
    private void Update()
    {
        timer += Time.deltaTime;

        while (timer >= realSecondsPerTick)
        {
            timer -= realSecondsPerTick;
            totalTicks++;

            if (totalTicks % TicksPerDay == 0)
            {
                days++;
            }

            OnTickPassed?.Invoke(totalTicks);
        }
    }
}
