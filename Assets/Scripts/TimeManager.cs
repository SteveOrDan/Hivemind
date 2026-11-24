using System;
using Unity.Netcode;
using UnityEngine;

// Gestisce il tempo globale di gioco: pausa, velocita, tick, e progresso del giorno.
//
// Sorgente unica di verita per tutto il sistema temporale:
//   - La TimeBar UI legge da qui (CurrentDay, DayProgress, IsPaused, CurrentTimeScale).
//   - Le api/larve/regine si abbonano a OnTickPassed.
//   - I bottoni di velocita e pausa chiamano SetTimeScale / SetPaused / TogglePause.
//
// Network-syncato via Unity Netcode for GameObjects:
//   - Il server (host) e l'autorita unica sul timer.
//   - Tutti i client vedono lo stesso IsPaused / CurrentTimeScale / TotalTicks / CurrentDay.
//   - Qualsiasi client puo richiedere pausa/cambio velocita: la richiesta viene
//     instradata al server via ServerRpc, il server modifica le NetworkVariable,
//     i client ricevono OnValueChanged e aggiornano il loro Time.timeScale locale.
//
// Quando non e in pausa, Time.timeScale viene impostato pari a CurrentTimeScale
// (1, 2, 3...). Questo fa scalare AUTOMATICAMENTE tutto cio che usa Time.deltaTime:
// movimento delle api, animazioni, fisica, e il timer interno di questo manager.
public class TimeManager : NetworkBehaviour
{
    // ─── Costanti di calendario ───────────────────────────────────────
    // Tutte le regole del calendario vivono qui. Modifica i valori in editor
    // sul GameObject TimeManager: tutti gli altri sistemi (TimeBar, TileStrip,
    // api che ascoltano OnTickPassed) leggono da qui, quindi cambiare un
    // valore lo propaga ovunque automaticamente.
    //
    // Esempi tipici:
    //   - Vuoi una stagione di 30 giorni? Setta DaysPerSeason = 30.
    //   - Vuoi un giorno reale piu corto? Abbassa RealSecondsPerHour
    //     (es. da 60 a 5 -> giorno = 2 minuti reali).

    [Header("Regole calendario (l'unica fonte di verita)")]
    [Tooltip("Numero di tick di gioco dentro un'ora di gioco. " +
             "Aumentalo per simulazioni piu fini (es. piu eventi per ora).")]
    [SerializeField] [Min(1)] private int ticksPerHour = 6;

    [Tooltip("Numero di ore dentro un giorno di gioco.")]
    [SerializeField] [Min(1)] private int hoursPerDay = 24;

    [Tooltip("Secondi reali = un'ora di gioco a velocita 1x. " +
             "Default 60 -> 1 ora di gioco al minuto reale -> 24 minuti per giorno.")]
    [SerializeField] [Min(0.1f)] private float realSecondsPerHour = 60f;

    [Tooltip("Quanti giorni dura una stagione. 4 stagioni in un anno.")]
    [SerializeField] [Min(1)] private int daysPerSeason = 60;

    [Tooltip("Offset iniziale del giorno-dell'anno applicato al giorno 1. " +
             "0 = il giorno 1 e il primo giorno di Primavera.")]
    [SerializeField] private int initialDayOfYearOffset;

    // Numero di stagioni in un anno. Costante per design (Spring/Summer/Autumn/Winter).
    public const int SeasonsPerYear = 4;

    // Se il server "salta" piu di questo numero di tick fra due aggiornamenti
    // (es. client che si connette a meta gioco), NON facciamo scattare
    // OnTickPassed per tutti i tick mancanti: troppo lavoro e non serve.
    private const int MaxTicksToFireOnCatchup = 100;

    public const int MinTimeScale = 1;
    public const int MaxTimeScale = 10;

    // ─── Configurazione iniziale (applicata dal server al primo spawn) ──

    [Header("Stato iniziale (applicato dal server al primo spawn)")]
    [SerializeField] [Range(MinTimeScale, MaxTimeScale)]
    private int initialTimeScale = 1;

    [SerializeField] private bool initialPaused;

    // ─── Stato network-syncato ────────────────────────────────────────

    // Tutte server-write (default). Read da chiunque.
    private readonly NetworkVariable<bool> _netIsPaused = new();
    private readonly NetworkVariable<int> _netTimeScale = new(1);
    private readonly NetworkVariable<int> _netTotalTicks = new();
    private readonly NetworkVariable<int> _netCurrentDay = new(1);

    // ─── Singleton ────────────────────────────────────────────────────

    public static TimeManager Instance { get; private set; }

    // ─── API pubblica (sola lettura) ──────────────────────────────────

    public bool IsPaused => _netIsPaused.Value;
    public int CurrentTimeScale => _netTimeScale.Value;
    public int TotalTicks => _netTotalTicks.Value;
    public int CurrentDay => _netCurrentDay.Value;

    // ─── API pubblica (calendario, sola lettura) ──────────────────────
    // Tutti gli altri sistemi (TimeBarUI, TimeBarTileStrip, ...) leggono da qui
    // invece di tenere i propri valori. Cosi cambiare una regola sul TimeManager
    // si propaga ovunque.

    public int TicksPerHour => Mathf.Max(1, ticksPerHour);
    public int HoursPerDay => Mathf.Max(1, hoursPerDay);
    public int TicksPerDay => TicksPerHour * HoursPerDay;
    public float RealSecondsPerHour => Mathf.Max(0.1f, realSecondsPerHour);
    public int DaysPerSeason => Mathf.Max(1, daysPerSeason);
    public int DaysPerYear => DaysPerSeason * SeasonsPerYear;
    public int InitialDayOfYearOffset => initialDayOfYearOffset;

    public int TickOfDay => _netTotalTicks.Value % TicksPerDay;
    public int TicksInOneDay => TicksPerDay;

    // Giorno-dell'anno corrente (0-based), derivato dal CurrentDay + offset iniziale.
    public int CurrentDayOfYear => Mod(InitialDayOfYearOffset + (CurrentDay - 1), DaysPerYear);

    // Indice della stagione corrente (0..SeasonsPerYear-1).
    // 0 = Spring, 1 = Summer, 2 = Autumn, 3 = Winter (convenzione TimeBarUI.Season).
    public int CurrentSeasonIndex => GetSeasonIndexForDayOfYear(CurrentDayOfYear);

    // Quale stagione cade su un giorno-dell'anno specifico (0-based)?
    // Usato dal TimeBarTileStrip per colorare i tile di giorni passati/futuri.
    public int GetSeasonIndexForDayOfYear(int dayOfYear)
    {
        return Mod(dayOfYear, DaysPerYear) / DaysPerSeason;
    }

    // Quale stagione cade su un giorno di gioco assoluto (1-based, lo stesso indice
    // che CurrentDay restituisce)?
    public int GetSeasonIndexForDay(int absoluteGameDay)
    {
        var dayOfYear = Mod(InitialDayOfYearOffset + (absoluteGameDay - 1), DaysPerYear);
        return GetSeasonIndexForDayOfYear(dayOfYear);
    }

    private static int Mod(int x, int m)
    {
        if (m <= 0) return 0;
        return (x % m + m) % m;
    }

    // Frazione (0..1) del giorno corrente, smoothata localmente dal _localTimer.
    // Il server alimenta _localTimer con Time.deltaTime; i client lo usano
    // solo per interpolare visivamente fra due tick syncati dal server.
    public float DayProgress
    {
        get
        {
            var ticksInDay = TickOfDay;
            var fractionalTick = BaseRealSecondsPerTick > 0f
                ? Mathf.Clamp01(_localTimer / BaseRealSecondsPerTick)
                : 0f;
            return (ticksInDay + fractionalTick) / TicksPerDay;
        }
    }

    // ─── Eventi (firmati come prima per backward-compat) ───────────────

    public event Action<int> OnTickPassed;
    public event Action<int> OnTimeScaleChanged;
    public event Action<bool> OnPauseChanged;
    public event Action<int> OnDayChanged;

    // ─── Stato interno ────────────────────────────────────────────────

    private float _localTimer;
    private bool _hasResumeState;
    private int _resumeTotalTicks;
    private int _resumeDay = 1;
    private bool _resumePaused;
    private int _resumeTimeScale = 1;
    public float BaseRealSecondsPerTick => RealSecondsPerHour / TicksPerHour;

    // ─── Lifecycle ────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        _localTimer = 0f;

        if (IsServer)
        {
            if (_hasResumeState)
            {
                _netIsPaused.Value = _resumePaused;
                _netTimeScale.Value = Mathf.Clamp(_resumeTimeScale, MinTimeScale, MaxTimeScale);
                _netTotalTicks.Value = _resumeTotalTicks;
                _netCurrentDay.Value = _resumeDay;
            }
            else
            {
                _netIsPaused.Value = initialPaused;
                _netTimeScale.Value = Mathf.Clamp(initialTimeScale, MinTimeScale, MaxTimeScale);
                _netTotalTicks.Value = 0;
                _netCurrentDay.Value = 1;
            }

            _hasResumeState = false;
        }

        _netIsPaused.OnValueChanged += HandlePauseValueChanged;
        _netTimeScale.OnValueChanged += HandleTimeScaleValueChanged;
        _netTotalTicks.OnValueChanged += HandleTotalTicksValueChanged;
        _netCurrentDay.OnValueChanged += HandleCurrentDayValueChanged;

        // Applichiamo subito Time.timeScale in base allo stato corrente
        // (utile sia per il server che per i client che si connettono dopo).
        ApplyLocalTimeScale();

        // Importante: Netcode NON chiama OnValueChanged per il valore iniziale
        // che un client riceve quando si connette (l'aggiornamento arriva PRIMA
        // di OnNetworkSpawn, prima che il client si abboni). Risultato: senza
        // questa rifase esplicita, un client che entra mentre il gioco e gia
        // a 3x vede Time.timeScale corretto ma la TimeBarUI resta su 1x perche
        // l'evento OnTimeScaleChanged non e mai partito.
        //
        // Quindi facciamo scattare a mano gli eventi C# con i valori attuali
        // delle NetworkVariable, cosi qualsiasi UI gia abbonata si allinea.
        // Per le UI che si abbonano DOPO OnNetworkSpawn, il loro hook iniziale
        // gia legge CurrentTimeScale/IsPaused/CurrentDay correttamente dal
        // TimeManager — quindi entrambe le rotte sono coperte.
        //
        // Niente OnTickPassed qui: per un client che entra a meta partita
        // farebbe scattare migliaia di tick a vuoto; il catch-up cap in
        // HandleTotalTicksValueChanged se ne occupa per gli update successivi.
        OnPauseChanged?.Invoke(_netIsPaused.Value);
        OnTimeScaleChanged?.Invoke(_netTimeScale.Value);
        OnDayChanged?.Invoke(_netCurrentDay.Value);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer)
        {
            _hasResumeState = true;
            _resumeTotalTicks = _netTotalTicks.Value;
            _resumeDay = _netCurrentDay.Value;
            _resumePaused = _netIsPaused.Value;
            _resumeTimeScale = _netTimeScale.Value;
        }

        _localTimer = 0f;

        _netIsPaused.OnValueChanged -= HandlePauseValueChanged;
        _netTimeScale.OnValueChanged -= HandleTimeScaleValueChanged;
        _netTotalTicks.OnValueChanged -= HandleTotalTicksValueChanged;
        _netCurrentDay.OnValueChanged -= HandleCurrentDayValueChanged;

        Time.timeScale = 1f;
    }

    public override void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
        }
    }

    public void ResetClock()
    {
        _hasResumeState = false;
        _resumeTotalTicks = 0;
        _resumeDay = 1;
        _resumePaused = false;
        _resumeTimeScale = 1;
        _localTimer = 0f;
    }

    private void Update()
    {
        if (!IsSpawned)
        {
            _localTimer = 0f;
            return;
        }

        // Time.deltaTime e gia scalato da Time.timeScale (che impostiamo in
        // ApplyLocalTimeScale). Quindi:
        //   - se in pausa: Time.timeScale = 0 -> deltaTime = 0 -> _localTimer fermo
        //   - se a 1x:     deltaTime normale  -> _localTimer al ritmo normale
        //   - se a 3x:     deltaTime triplo   -> _localTimer 3x piu veloce
        _localTimer += Time.deltaTime;

        // Solo il server fa effettivamente scattare i tick. I client li
        // ricevono via NetworkVariable e li propagano agli ascoltatori locali
        // dentro HandleTotalTicksValueChanged.
        if (!IsServer || !IsSpawned)
            return;

        while (!IsPaused && _localTimer >= BaseRealSecondsPerTick)
        {
            _localTimer -= BaseRealSecondsPerTick;
            var nextTotal = _netTotalTicks.Value + 1;
            _netTotalTicks.Value = nextTotal;

            if (nextTotal % TicksPerDay == 0)
                _netCurrentDay.Value = _netCurrentDay.Value + 1;
        }
    }

    // ─── API pubblica (modifica stato) ────────────────────────────────
    // Chiunque puo chiamare questi metodi. Se sono io il server li applico
    // direttamente; se sono un client li instrado al server via ServerRpc.

    public void SetPaused(bool paused)
    {
        if (!IsSpawned) return;

        if (IsServer)
            ApplyPausedOnServer(paused);
        else
            RequestSetPausedServerRpc(paused);
    }

    public void TogglePause()
    {
        SetPaused(!IsPaused);
    }

    public void SetTimeScale(int newTimeScale)
    {
        if (!IsSpawned) return;

        var clamped = Mathf.Clamp(newTimeScale, MinTimeScale, MaxTimeScale);

        if (IsServer)
            ApplyTimeScaleOnServer(clamped);
        else
            RequestSetTimeScaleServerRpc(clamped);
    }

    // ─── ServerRpc (richieste dei client) ─────────────────────────────

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestSetPausedServerRpc(bool paused)
    {
        ApplyPausedOnServer(paused);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestSetTimeScaleServerRpc(int newTimeScale)
    {
        ApplyTimeScaleOnServer(Mathf.Clamp(newTimeScale, MinTimeScale, MaxTimeScale));
    }

    private void ApplyPausedOnServer(bool paused)
    {
        if (_netIsPaused.Value == paused) return;
        _netIsPaused.Value = paused;
        // OnValueChanged si occupa di propagare ovunque (incluso server stesso).
    }

    private void ApplyTimeScaleOnServer(int newTimeScale)
    {
        if (_netTimeScale.Value == newTimeScale) return;
        _netTimeScale.Value = newTimeScale;
    }

    // ─── Handler delle NetworkVariable ───────────────────────────────
    // Eseguiti su tutti i peer (client + host) quando la NV cambia valore.

    private void HandlePauseValueChanged(bool prev, bool now)
    {
        ApplyLocalTimeScale();
        OnPauseChanged?.Invoke(now);
    }

    private void HandleTimeScaleValueChanged(int prev, int now)
    {
        ApplyLocalTimeScale();
        OnTimeScaleChanged?.Invoke(now);
    }

    private void HandleTotalTicksValueChanged(int prev, int now)
    {
        // Sul client puro, riallineiamo localTimer ogni volta che riceviamo
        // un tick: il server ha appena fatto scattare un tick, quindi anche
        // noi azzeriamo la finestra di interpolazione per evitare drift visibile.
        // Sul server invece il _localTimer va mantenuto: il sottratto e gia
        // stato fatto in Update.
        if (!IsServer)
            _localTimer = 0f;

        var diff = now - prev;

        // Catch-up troppo grande (es. client che entra a meta partita):
        // saltiamo l'invocazione di OnTickPassed per i tick mancanti.
        if (diff <= 0 || diff > MaxTicksToFireOnCatchup)
            return;

        // Diff piccola (1 in steady state, qualche unita se la rete ha batchato):
        // facciamo scattare OnTickPassed per ogni tick intermedio, cosi le api
        // ricevono tutti i loro tick anche su client puro.
        for (var t = prev + 1; t <= now; t++)
            FireTick(t);
    }

    private void HandleCurrentDayValueChanged(int prev, int now)
    {
        OnDayChanged?.Invoke(now);
    }

    // Imposta Time.timeScale di Unity in base allo stato corrente.
    // 0 in pausa, altrimenti pari alla velocita corrente (1, 2, 3, ...).
    // Cosi tutto cio che usa Time.deltaTime scala automaticamente.
    private void ApplyLocalTimeScale()
    {
        if (!IsSpawned)
        {
            Time.timeScale = 1f;
            return;
        }

        Time.timeScale = _netIsPaused.Value
            ? 0f
            : Mathf.Max(1, _netTimeScale.Value);
    }
    
    private void FireTick(int tick)
    {
        var handlers = OnTickPassed;
        if (handlers == null) return;

        foreach (var handler in handlers.GetInvocationList())
        {
            try { ((Action<int>)handler).Invoke(tick); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}