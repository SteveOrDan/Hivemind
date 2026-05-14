using System.Collections.Generic;
using EditSystem;
using EditSystem.CellEditMode;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class HiveRegistry
{
    private static readonly Dictionary<ulong, HiveEntry> Registry = new();
    private static readonly Dictionary<Tilemap, ulong> TilemapOwnership = new();

    public static void Register(ulong playerId, HiveEntry entry)
    {
        Registry[playerId] = entry;
        Debug.Log($"[HiveRegistry] Registered hive for player {playerId}.");
    }

    public static void Unregister(ulong playerId)
    {
        if (!Registry.Remove(playerId))
            Debug.LogWarning($"[HiveRegistry] Player {playerId} was not registered.");
        else
            Debug.Log($"[HiveRegistry] Unregistered hive for player {playerId}.");

        // Keep tilemap ownership in sync automatically
        var toRemove = new List<Tilemap>();
        foreach (var kvp in TilemapOwnership)
            if (kvp.Value == playerId)
                toRemove.Add(kvp.Key);
        foreach (var tm in toRemove) TilemapOwnership.Remove(tm);
    }

    public static void RegisterTilemap(Tilemap tm, ulong playerId)
    {
        TilemapOwnership[tm] = playerId;
    }

    public static void UnregisterTilemap(Tilemap tm)
    {
        TilemapOwnership.Remove(tm);
    }

    public static bool TryGetOwner(Tilemap tm, out ulong playerId)
    {
        return TilemapOwnership.TryGetValue(tm, out playerId);
    }

    public static bool TryGet(ulong playerId, out HiveEntry entry)
    {
        return Registry.TryGetValue(playerId, out entry);
    }

    public static IReadOnlyCollection<ulong> GetAllPlayerIds()
    {
        return Registry.Keys;
    }

    public static IReadOnlyCollection<HiveEntry> GetAllEntries()
    {
        return Registry.Values;
    }

    public static IReadOnlyDictionary<ulong, HiveEntry> GetRegistry()
    {
        return Registry;
    }

    public static void Clear()
    {
        Registry.Clear();
        TilemapOwnership.Clear();
        Debug.Log("[HiveRegistry] Registry cleared.");
    }

    public static void DebugRegistry()
    {
        foreach (var entry in Registry)
            Debug.Log($"Player: {entry.Key}\n" +
                      $"Hive rooms: {entry.Value.HiveData.rooms}\n" +
                      $"Hive offset: {entry.Value.AxialOffset}\n");
    }

    public class HiveEntry
    {
        public Vector2Int AxialOffset;
        public HiveData HiveData;
        public PlayerHive PlayerHive;
        public PlayerNumTag PlayerNumTag;

        public HiveEntry(
            PlayerNumTag playerNumTag = default,
            HiveData hiveData = null,
            Vector2Int axialOffset = default,
            PlayerHive playerHive = null)
        {
            PlayerNumTag = playerNumTag;
            HiveData = hiveData;
            AxialOffset = axialOffset;
            PlayerHive = playerHive;
        }
    }
}