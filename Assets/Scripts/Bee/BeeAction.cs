using UnityEngine;

// Tipi di azione che un'ape puo avere nel proprio flusso decisionale.
public enum ActionType
{
    Wandering,
    Sleeping,
    WorkingAtBench,
    OnExpedition,
    Fertilizing
}

// Rappresenta una singola azione assegnabile a un'ape.
// La destinazione e opzionale: alcune azioni avvengono verso un punto preciso,
// altre invece sono concettuali (ad esempio una spedizione fuori scena).
public class BeeAction
{
    private ActionType actionType;
    private Vector3 destination;
    private int tickDuration;
    

    // Costruisce un'azione con una destinazione precisa nel mondo.
    public BeeAction(ActionType actionType, Vector3 destination, int duration)
    {
        this.actionType = actionType;
        this.destination = destination;
        this.tickDuration = duration;
    }

    // Restituisce il tipo di azione.
    public ActionType GetActionType()
    {
        return actionType;
    }

    // Restituisce la destinazione dell'azione.
    // Va letta solo se HasDestination() ritorna true.
    public Vector3 GetDestination()
    {
        return destination;
    }

    public int GetDuration()
    {
        return tickDuration; 
    }

    // Indica se questa azione possiede una destinazione concreta.
    public bool HasDestination()
    {
        if(destination==Vector3.zero)
            return false;

        return true;
    }

    // Rappresentazione testuale dell'azione utile per debug e log.
    public override string ToString()
    {
        return HasDestination()
            ? $"Action(Type: {actionType}, Destination: {destination}, Duration: {tickDuration} ticks)"
            : $"Action(Type: {actionType}, Destination: None, Duration: {tickDuration} ticks)";
    }
}
