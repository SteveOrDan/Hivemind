using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Elenco dei tipi di risorse globali gestite dal gioco.
public enum GameResource
{
    Honey,
    Resin,
    Water,
    Glue,
    Pollen,
    Nectar,
    Food
}

[Serializable]
public struct PlayerResources : INetworkSerializable, IEquatable<PlayerResources>
{
    public int honey;
    public int resin;
    public int water;
    public int glue;
    public int pollen;
    public int nectar;
    public int food;

    public int Get(GameResource resource) => resource switch
    {
        GameResource.Honey => honey,
        GameResource.Resin => resin,
        GameResource.Water => water,
        GameResource.Glue => glue,
        GameResource.Pollen => pollen,
        GameResource.Nectar => nectar,
        GameResource.Food => food,
        _ => 0
    };

    public void Set(GameResource resource, int value)
    {
        switch (resource)
        {
            case GameResource.Honey: honey = value; break;
            case GameResource.Resin: resin = value; break;
            case GameResource.Water: water = value; break;
            case GameResource.Glue: glue = value; break;
            case GameResource.Pollen: pollen = value; break;
            case GameResource.Nectar: nectar = value; break;
            case GameResource.Food: food = value; break;
        }
    }

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref honey);
        serializer.SerializeValue(ref resin);
        serializer.SerializeValue(ref water);
        serializer.SerializeValue(ref glue);
        serializer.SerializeValue(ref pollen);
        serializer.SerializeValue(ref nectar);
        serializer.SerializeValue(ref food);
    }

    public bool Equals(PlayerResources other) =>
        honey == other.honey &&
        resin == other.resin &&
        water == other.water &&
        glue == other.glue &&
        pollen == other.pollen &&
        nectar == other.nectar &&
        food == other.food;
}

public class ResourcesManager : NetworkBehaviour
{
    public static ResourcesManager Instance { get; private set; }

    [SerializeField] private ResourcesManagerUI resourcesManagerUI;
    
    private readonly NetworkVariable<PlayerResources>[] _networkedPlayerResources = new NetworkVariable<PlayerResources>[4];
    private readonly Dictionary<ulong, int> _clientToSlot = new();
    
    [Serializable]
    public struct GameResourceData {
        public GameResource resourceType;
        public int amount;
    }
    
    [SerializeField] private List<GameResourceData> startingResources;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject); 
            return;
        }
        
        Instance = this;

        InitializeResources();
    }
    
    private void InitializeResources()
    {
        for (int i = 0; i < 4; i++)
            _networkedPlayerResources[i] = new NetworkVariable<PlayerResources>(
                readPerm: NetworkVariableReadPermission.Everyone,
                writePerm: NetworkVariableWritePermission.Server
            );
    }

    public void RegisterPlayer(ulong clientId)
    {
        _clientToSlot[clientId] = GetNextFreeSlot();
    }
    
    private int GetNextFreeSlot()
    {
        var usedSlots = new HashSet<int>(_clientToSlot.Values);
        for (int i = 0; i < 4; i++)
            if (!usedSlots.Contains(i)) return i;

        throw new Exception("Session is full");
    }

    public void SetResource(ulong clientId, GameResource resource, int amount)
    {
        if (!IsServer || !_clientToSlot.TryGetValue(clientId, out int slot)) return;

        PlayerResources current = _networkedPlayerResources[slot].Value;
        current.Set(resource, amount);
        _networkedPlayerResources[slot].Value = current; // triggers sync
    }

    public int GetResource(ulong clientId, GameResource resource)
    {
        if (!_clientToSlot.TryGetValue(clientId, out int slot)) return 0;
        
        return _networkedPlayerResources[slot].Value.Get(resource);
    }

    public int GetTotalResource(GameResource resource)
    {
        int total = 0;
        
        foreach (var resources in _networkedPlayerResources)
        {
            total += resources.Value.Get(resource);
        }

        return total;
    }

    public void OnResourceChanged(int slot, 
        Action<PlayerResources, PlayerResources> callback)
    {
        _networkedPlayerResources[slot].OnValueChanged += 
            (prev, next) => callback(prev, next);
    }

    public void Gain(GameResource resource, int amount)
    {
        // TODO: Implement
        
    }
    
    public bool Consume(GameResource resource, int amount)
    {
        // TODO: Implement
        
        return true;
    }
}