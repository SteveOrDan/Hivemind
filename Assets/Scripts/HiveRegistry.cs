using System.Collections.Generic;
using SaveAndLoad;
using UnityEngine;

public static class HiveRegistry
{
    public readonly struct HiveEntry
    {
        public readonly HiveData HiveData;
        public readonly Vector2Int AxialOffset;
        public readonly Transform TilemapsParent;

        public HiveEntry(HiveData hiveData, Vector2Int axialOffset, Transform tilemapsParent)
        {
            HiveData = hiveData;
            AxialOffset = axialOffset;
            TilemapsParent = tilemapsParent;
        }

        public HiveEntry WithHiveData(HiveData hiveData) =>
            new HiveEntry(hiveData, AxialOffset, TilemapsParent);

        public HiveEntry WithCellOffset(Vector2Int cellOffset) =>
            new HiveEntry(HiveData, cellOffset, TilemapsParent);

        public HiveEntry WithTilemapsParent(Transform tilemapsParent) =>
            new HiveEntry(HiveData, AxialOffset, tilemapsParent);
    }

    private static readonly Dictionary<ulong, HiveEntry> Registry = new();

    public static void Register(ulong playerId, HiveData hiveData, Vector2Int cellOffset, Transform tilemapsParent)
    {
        Registry[playerId] = new HiveEntry(hiveData, cellOffset, tilemapsParent);
        Debug.Log($"[HiveRegistry] Registered hive for player {playerId}.");
    }

    public static void Unregister(ulong playerId)
    {
        if (!Registry.Remove(playerId))
            Debug.LogWarning($"[HiveRegistry] Player {playerId} was not registered.");
        else
            Debug.Log($"[HiveRegistry] Unregistered hive for player {playerId}.");
    }

    public static void SetHiveData(ulong playerId, HiveData hiveData)
    {
        Registry[playerId] = Registry.TryGetValue(playerId, out var entry)
            ? entry.WithHiveData(hiveData)
            : new HiveEntry(hiveData, Vector2Int.zero, null);
    }

    public static void SetCellOffset(ulong playerId, Vector2Int cellOffset)
    {
        Registry[playerId] = Registry.TryGetValue(playerId, out var entry)
            ? entry.WithCellOffset(cellOffset)
            : new HiveEntry(null, cellOffset, null);
    }

    public static void SetTilemapsParent(ulong playerId, Transform tilemapsParent)
    {
        Registry[playerId] = Registry.TryGetValue(playerId, out var entry)
            ? entry.WithTilemapsParent(tilemapsParent)
            : new HiveEntry(null, Vector2Int.zero, tilemapsParent);
    }

    public static bool TryGet(ulong playerId, out HiveEntry entry)
    {
        return Registry.TryGetValue(playerId, out entry);
    }

    public static IReadOnlyCollection<ulong> GetAllPlayerIds() => Registry.Keys;

    public static IReadOnlyCollection<HiveEntry> GetAllEntries() => Registry.Values;
    
    public static IReadOnlyDictionary<ulong, HiveEntry> GetRegistry() => Registry;

    public static void Clear()
    {
        Registry.Clear();
        Debug.Log("[HiveRegistry] Registry cleared.");
    }

    public static void DebugRegistry()
    {
        foreach (var entry in Registry)
        {
            Debug.Log($"Player: {entry.Key}\n" +
                      $"Hive ID: {entry.Value.HiveData.id}\n" +
                      $"Hive name: {entry.Value.HiveData.name}" +
                      $"Hive rooms: {entry.Value.HiveData.rooms}" +
                      $"Hive offset: {entry.Value.AxialOffset}");
        }
    }
}