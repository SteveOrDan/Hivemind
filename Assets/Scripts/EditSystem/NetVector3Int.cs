using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace EditSystem
{
    /// <summary>
    ///     NGO-serializable wrapper for Vector3Int.
    ///     Use this in all RPC signatures instead of Vector3Int directly.
    /// </summary>
    public struct NetVector3Int : INetworkSerializable
    {
        public int X, Y, Z;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref X);
            serializer.SerializeValue(ref Y);
            serializer.SerializeValue(ref Z);
        }

        public Vector3Int ToVector3Int()
        {
            return new Vector3Int(X, Y, Z);
        }

        public static NetVector3Int From(Vector3Int v)
        {
            return new NetVector3Int { X = v.x, Y = v.y, Z = v.z };
        }

        public static NetVector3Int[] FromCollection(IEnumerable<Vector3Int> source)
        {
            var list = new List<NetVector3Int>();
            foreach (var v in source)
                list.Add(From(v));
            return list.ToArray();
        }

        public static Vector3Int[] ToArray(NetVector3Int[] source)
        {
            var result = new Vector3Int[source.Length];
            for (var i = 0; i < source.Length; i++)
                result[i] = source[i].ToVector3Int();
            return result;
        }
    }
}