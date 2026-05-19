using System;
using Unity.Netcode;
using UnityEngine;

namespace Bee
{
    // Versione network-serializable di BeeAction.
    // BeeAction e una classe e contiene un enum -> non puo essere usato direttamente
    // dentro NetworkVariable / NetworkList. BeeActionData e uno struct con campi
    // primitivi che attraversa la rete senza problemi.
    //
    // Convenzione:
    //   - "Empty" significa nessuna azione corrente (Type = SentinelEmpty).
    //   - Su client, BeeActionData ricevuti via NetworkVariable vengono convertiti
    //     in BeeAction tramite ToBeeAction() per essere consumati dalla UI esistente.
    [Serializable]
    public struct BeeActionData : INetworkSerializable, IEquatable<BeeActionData>
    {
        // Usiamo -1 come sentinella "nessuna azione" cosi non collidiamo con ActionType.
        public const int SentinelEmpty = -1;

        public int Type;
        public Vector3 Destination;
        public int Duration;

        public static BeeActionData Empty => new() { Type = SentinelEmpty };

        public bool IsEmpty => Type == SentinelEmpty;

        public ActionType ActionType => (ActionType)Type;

        public static BeeActionData From(BeeAction action)
        {
            if (action == null) return Empty;
            return new BeeActionData
            {
                Type = (int)action.GetActionType(),
                Destination = action.GetDestination(),
                Duration = action.GetDuration()
            };
        }

        public BeeAction ToBeeAction()
        {
            if (IsEmpty) return null;
            return new BeeAction((ActionType)Type, Destination, Duration);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Type);
            serializer.SerializeValue(ref Destination);
            serializer.SerializeValue(ref Duration);
        }

        public bool Equals(BeeActionData other)
        {
            return Type == other.Type
                   && Destination == other.Destination
                   && Duration == other.Duration;
        }

        public override bool Equals(object obj) => obj is BeeActionData other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Type, Destination, Duration);
    }
}