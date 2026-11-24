using EditSystem.WorkbenchEditMode;
using UnityEngine;

namespace Bee
{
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
        private readonly ActionType _actionType;
        private readonly Vector3 _destination;
        private readonly int _tickDuration;
        private readonly bool _hasDestination;


        // Costruisce un'azione con una destinazione precisa nel mondo.
        public BeeAction(ActionType actionType, Vector3 destination, int duration, Workbench workbench = null)
        {
            this._actionType = actionType;
            this._destination = destination;
            _tickDuration = duration;
            _hasDestination = true;
            Workbench = workbench;
        }

        public BeeAction(ActionType actionType, int duration, Workbench workbench = null)
        {
            _actionType = actionType;
            _destination = Vector3.zero;
            _tickDuration = duration;
            _hasDestination = false;
            Workbench = workbench;
        }

        public Workbench Workbench { get; }

        // Restituisce il tipo di azione.
        public ActionType GetActionType()
        {
            return _actionType;
        }

        // Restituisce la destinazione dell'azione.
        // Va letta solo se HasDestination() ritorna true.
        public Vector3 GetDestination()
        {
            return _destination;
        }

        public int GetDuration()
        {
            return _tickDuration;
        }

        // Indica se questa azione possiede una destinazione concreta.
        public bool HasDestination()
        {
            return _hasDestination;
        }

        // Rappresentazione testuale dell'azione utile per debug e log.
        public override string ToString()
        {
            return HasDestination()
                ? $"Action(Type: {_actionType}, Destination: {_destination}, Duration: {_tickDuration} ticks)"
                : $"Action(Type: {_actionType}, Destination: None, Duration: {_tickDuration} ticks)";
        }
    }
}