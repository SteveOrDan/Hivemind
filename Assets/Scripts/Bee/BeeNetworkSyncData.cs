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
        public bool HasDestination;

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
                Duration = action.GetDuration(),
                HasDestination = action.HasDestination()
            };
        }

        public BeeAction ToBeeAction()
        {
            if (IsEmpty) return null;
            return HasDestination
                ? new BeeAction((ActionType)Type, Destination, Duration)
                : new BeeAction((ActionType)Type, Duration);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Type);
            serializer.SerializeValue(ref Destination);
            serializer.SerializeValue(ref Duration);
            serializer.SerializeValue(ref HasDestination);
        }

        public bool Equals(BeeActionData other)
        {
            return Type == other.Type
                   && Destination == other.Destination
                   && Duration == other.Duration
                   && HasDestination == other.HasDestination;
        }

        public override bool Equals(object obj) => obj is BeeActionData other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Type, Destination, Duration, HasDestination);
    }

    [Serializable]
    public struct BeeStatsData : INetworkSerializable, IEquatable<BeeStatsData>
    {
        public float lifeSpan;
        public float aggression;
        public float luck;
        public float movementSpeed;
        public float resourceGathering;
        public float energy;
        public float hunger;
        public float size;
        public float workSpeed;
        public float sweetness;
        public int amountToEat;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref lifeSpan);
            serializer.SerializeValue(ref aggression);
            serializer.SerializeValue(ref luck);
            serializer.SerializeValue(ref movementSpeed);
            serializer.SerializeValue(ref resourceGathering);
            serializer.SerializeValue(ref energy);
            serializer.SerializeValue(ref hunger);
            serializer.SerializeValue(ref size);
            serializer.SerializeValue(ref workSpeed);
            serializer.SerializeValue(ref sweetness);
            serializer.SerializeValue(ref amountToEat);
        }

        public bool Equals(BeeStatsData other)
        {
            return lifeSpan == other.lifeSpan
                   && aggression == other.aggression
                   && luck == other.luck
                   && movementSpeed == other.movementSpeed
                   && resourceGathering == other.resourceGathering
                   && energy == other.energy
                   && hunger == other.hunger
                   && size == other.size
                   && workSpeed == other.workSpeed
                   && sweetness == other.sweetness
                   && amountToEat == other.amountToEat;
        }

        public override bool Equals(object obj) => obj is BeeStatsData other && Equals(other);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            hash.Add(lifeSpan);
            hash.Add(aggression);
            hash.Add(luck);
            hash.Add(movementSpeed);
            hash.Add(resourceGathering);
            hash.Add(energy);
            hash.Add(hunger);
            hash.Add(size);
            hash.Add(workSpeed);
            hash.Add(sweetness);
            hash.Add(amountToEat);
            return hash.ToHashCode();
        }
    }
}