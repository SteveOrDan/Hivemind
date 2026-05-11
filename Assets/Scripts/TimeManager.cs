using UnityEngine;

// Gestisce il tempo globale del gioco e invia un tick a tutti i sistemi che ne hanno bisogno.
public class TimeManager : MonoBehaviour
{
    // Numero di tick che compongono una giornata completa in-game.
    private const int TicksPerGameHour = 6;
    private const int HoursPerDay = 24;
    private const int TicksPerDay = HoursPerDay * TicksPerGameHour;
    private const float RealSecondsPerGameHour = 60f;

    // Singleton globale per permettere agli altri script di accedere facilmente al tempo di gioco.
    public static TimeManager Instance { get; private set; }

    // Evento lanciato ogni volta che passa un tick.
    public event System.Action<int> OnTickPassed;

    // Evento lanciato quando cambia il moltiplicatore globale del tempo.
    public event System.Action<int> OnTimeScaleChanged;

    // Moltiplicatore globale del tempo di gioco.
    // 1 = normale, 2 = doppia velocita, 3 = tripla velocita, ecc.
    [SerializeField] private int timeScale = 1;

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

    // Restituisce il moltiplicatore globale del tempo attualmente in uso.
    public int CurrentTimeScale => timeScale;

    // Numero di secondi reali necessari per far avanzare di un tick il tempo di gioco a velocita 1x.
    // Viene calcolato da costanti per evitare incoerenze con vecchi valori serializzati in scena.
    private float BaseRealSecondsPerTick => RealSecondsPerGameHour / TicksPerGameHour;

    // Registra questa istanza come singleton del TimeManager.
    private void Awake()
    {
        Instance = this;
        timeScale = Mathf.Max(1, timeScale);
        Debug.Log($"[TimeManager] Awake. TicksPerDay: {TicksPerDay}, TicksPerGameHour: {TicksPerGameHour}, BaseRealSecondsPerTick: {BaseRealSecondsPerTick}, TimeScale: {timeScale}");
    }

    // Avanza il tempo globale, aggiorna il conteggio dei giorni e notifica i listener ad ogni tick.
    private void Update()
    {
        timer += Time.deltaTime * timeScale;

        while (timer >= BaseRealSecondsPerTick)
        {
            timer -= BaseRealSecondsPerTick;
            totalTicks++;

            if (totalTicks % TicksPerDay == 0)
            {
                days++;
            }

            OnTickPassed?.Invoke(totalTicks);
        }
    }

    // Imposta la velocita globale del tempo di gioco.
    // Non modifica il significato del tick: accelera solo quanto velocemente i tick arrivano nel tempo reale.
    public void SetTimeScale(int newTimeScale)
    {
        int clampedTimeScale = Mathf.Max(1, newTimeScale);

        if (clampedTimeScale == timeScale)
            return;

        timeScale = clampedTimeScale;
        OnTimeScaleChanged?.Invoke(timeScale);
    }
}
