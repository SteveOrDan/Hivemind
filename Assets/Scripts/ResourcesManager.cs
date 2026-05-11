using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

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
    // Resources are saved as floats but visualized as integer numbers in the UI
    public float honey;
    public float resin;
    public float water;
    public float glue;
    public float pollen;
    public float nectar;
    public float food;

    public float Get(GameResource resource) => resource switch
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

    public void Set(GameResource resource, float value)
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
        Mathf.Approximately(honey, other.honey) &&
        Mathf.Approximately(resin, other.resin) &&
        Mathf.Approximately(water, other.water) &&
        Mathf.Approximately(glue, other.glue) &&
        Mathf.Approximately(pollen, other.pollen) &&
        Mathf.Approximately(nectar, other.nectar) &&
        Mathf.Approximately(food, other.food);

    public override string ToString()
    {
        return $"Honey: {honey}, Resin: {resin}, Water: {water}, Glue: {glue}, Pollen: {pollen}, Nectar: {nectar}, Food: {food}";
    }
}

public class ResourcesManager : NetworkBehaviour
{
    public static ResourcesManager Instance { get; private set; }

    [SerializeField] private ResourcesManagerUI resourcesManagerUI;
    
    private readonly NetworkVariable<PlayerResources> _res0 = new ();
    private readonly NetworkVariable<PlayerResources> _res1 = new ();
    private readonly NetworkVariable<PlayerResources> _res2 = new ();
    private readonly NetworkVariable<PlayerResources> _res3 = new ();

    private NetworkVariable<PlayerResources>[] _networkedPlayerResources;
    private readonly Dictionary<ulong, int> _clientToSlot = new();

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

    private void Update()
    {
        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            Gain(GameResource.Honey, 10);
        }
    }

    private void InitializeResources()
    {
        _networkedPlayerResources = new[] { _res0, _res1, _res2, _res3 };

        for (int i = 0; i < _networkedPlayerResources.Length; i++)
        {
            int slotIndex = i;
            _networkedPlayerResources[i].OnValueChanged += (_, next) =>
            {
                ulong playerId = GetClientIdFromSlot(slotIndex);
                OnResourceValueChange(playerId, next);
            };
        }
        
        Debug.Log("[Resources Manager] Initialized resources");
    }

    private ulong GetClientIdFromSlot(int slot)
    {
        foreach (var kvp in _clientToSlot)
        {
            if (kvp.Value == slot)
                return kvp.Key;
        }
        return 0;
    }

    private void OnResourceValueChange(ulong playerId, PlayerResources resources)
    {
        UpdateAllPlayersTexts();

        SaveResourcesData(playerId, resources);
    }

    private void SaveResourcesData(ulong playerId, PlayerResources resources)
    {
        if (NetworkManager.LocalClientId != playerId)
            return;
        
        GameManager.Instance.currentGameData.playerResources = resources;
    }
    
    private void UpdateAllPlayersTexts()
    {
        PlayerResources totalResources = new PlayerResources();

        foreach (var resource in _networkedPlayerResources)
        {
            totalResources.honey += resource.Value.honey;
            totalResources.resin += resource.Value.resin;
            totalResources.water += resource.Value.water;
            totalResources.glue += resource.Value.glue;
            totalResources.pollen += resource.Value.pollen;
            totalResources.nectar += resource.Value.nectar;
            totalResources.food += resource.Value.food;
        }
        
        resourcesManagerUI.UpdateAllResourcesUI(totalResources);
        // UpdateAllTextsClientRpc(totalResources);
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void UpdateAllTextsClientRpc(PlayerResources resources)
    {
        resourcesManagerUI.UpdateAllResourcesUI(resources);
    }

    public void RegisterPlayer(ulong clientId, PlayerResources resources)
    {
        if (!IsServer) return;
        
        _clientToSlot[clientId] = GetNextFreeSlot();

        if (!_clientToSlot.TryGetValue(clientId, out int slot))
        {
            Debug.LogWarning($"[ResourcesManager] RegisterPlayer: failed to get slot for client {clientId}");
            return;
        }

        if (_networkedPlayerResources[_clientToSlot[clientId]] == null)
        {
            Debug.LogWarning($"[ResourcesManager] RegisterPlayer: network variable for slot {slot} is null");
            return;
        }
        
        Debug.Log($"[ResourcesManager] Registered player {clientId} in slot {slot} with resources: {resources}");
        
        _networkedPlayerResources[_clientToSlot[clientId]].Value = resources;
        
        // UpdateAllPlayersTexts();
    }
    
    private int GetNextFreeSlot()
    {
        var usedSlots = new HashSet<int>(_clientToSlot.Values);
        for (int i = 0; i < 4; i++)
            if (!usedSlots.Contains(i)) return i;

        throw new Exception("Session is full");
    }

    public float GetResource(ulong clientId, GameResource resource)
    {
        if (!_clientToSlot.TryGetValue(clientId, out int slot)) return 0;
        
        return _networkedPlayerResources[slot].Value.Get(resource);
    }

    public float GetTotalResource(GameResource resource)
    {
        float total = 0;
        
        foreach (var resources in _networkedPlayerResources)
        {
            total += resources.Value.Get(resource);
        }

        return total;
    }

    #region Gain resource
    public void Gain(GameResource resource, float amount)
    {
        GainServerRpc(resource, amount);
    }
    
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void GainServerRpc(GameResource resource, float amount)
    {
        if (amount < 0)
        {
            Debug.LogWarning($"[ResourcesManager] Gain: amount must be positive. Given: {amount}");
            return;
        }

        foreach (var slot in _clientToSlot.Values)
        {
            PlayerResources current = _networkedPlayerResources[slot].Value;
            current.Set(resource, current.Get(resource) + amount / _clientToSlot.Count);
            _networkedPlayerResources[slot].Value = current;
        }
    }
    #endregion
    
    #region Consume resource
    public bool Consume(GameResource resource, float amount)
    {
        if (amount < 0)
        {
            Debug.LogWarning($"[ResourcesManager] Consume: amount must be positive. Given: {amount}");
            return false;
        }
        
        if (GetTotalResource(resource) < amount)
        {
            Debug.LogWarning($"[ResourcesManager] Consume: not enough {resource}. Required: {amount}, Available: {GetTotalResource(resource)}");
            return false;
        }

        ConsumeServerRpc(resource, amount);
        
        return true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ConsumeServerRpc(GameResource resource, float amount)
    {
        ConsumeRecursive(resource, amount, new List<int>(_clientToSlot.Values));
    }

    private void ConsumeRecursive(GameResource resource, float amount, List<int> availablePlayerSlots)
    {
        float unpaidResAmount = 0;
        List<int> newAvailablePlayerSlots = new List<int>();

        foreach (var slot in availablePlayerSlots)
        {
            PlayerResources current = _networkedPlayerResources[slot].Value;
            float newValue = current.Get(resource) - amount / _clientToSlot.Count;
            
            if (newValue < 0)
            {
                current.Set(resource, 0);
                
                unpaidResAmount += -newValue;
            }
            else
            {
                current.Set(resource, newValue);
                newAvailablePlayerSlots.Add(slot);
            }
            
            _networkedPlayerResources[slot].Value = current;
        }
        
        if (unpaidResAmount > 0)
        {
            ConsumeRecursive(resource, unpaidResAmount, newAvailablePlayerSlots);
        }
    }
    #endregion
}