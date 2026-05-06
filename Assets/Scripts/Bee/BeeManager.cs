using System.Collections.Generic;
using UnityEngine;

// Tiene traccia di tutte le api attualmente vive in scena e fornisce
// utility aggregate, ad esempio il consumo medio giornaliero di cibo.
public class BeeManager : MonoBehaviour
{
    // Singleton globale per accedere facilmente al manager delle api.
    public static BeeManager Instance { get; private set; }

    // Lista delle api vive registrate in questo momento.
    private readonly List<Bee> livingBees = new List<Bee>();

    // Espone una vista in sola lettura della lista api attualmente vive.
    public IReadOnlyList<Bee> LivingBees => livingBees;

    // Registra il singleton e raccoglie le api gia presenti in scena.
    private void Awake()
    {
        Instance = this;
        RegisterExistingBeesInScene();
    }

    // Aggiunge un'ape alla lista se non e gia presente.
    public void RegisterBee(Bee bee)
    {
        if (bee == null || livingBees.Contains(bee))
            return;

        livingBees.Add(bee);
    }

    // Rimuove un'ape dalla lista quando viene distrutta o disattivata.
    public void UnregisterBee(Bee bee)
    {
        if (bee == null)
            return;

        livingBees.Remove(bee);
    }

    // Restituisce il consumo medio giornaliero complessivo di cibo di tutte le api vive.
    // Il calcolo tiene conto della frequenza dei pasti di ogni ape:
    // - mangia una volta ogni 2 giorni => amountToEat / 2
    // - mangia 2 volte al giorno     => amountToEat * 2
    public float GetDailyFoodConsumptionRate()
    {
        float totalDailyConsumption = 0f;

        for (int i = 0; i < livingBees.Count; i++)
        {
            Bee bee = livingBees[i];

            if (bee == null)
                continue;

            totalDailyConsumption += bee.GetDailyFoodConsumption();
        }

        return totalDailyConsumption;
    }

    // Sincronizza il manager con eventuali Bee gia presenti in scena
    // prima che queste possano fare OnEnable.
    private void RegisterExistingBeesInScene()
    {
        livingBees.Clear();

        Bee[] sceneBees = FindObjectsByType<Bee>(FindObjectsSortMode.None);
        for (int i = 0; i < sceneBees.Length; i++)
            RegisterBee(sceneBees[i]);
    }
}
