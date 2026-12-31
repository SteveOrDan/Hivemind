using System;
using System.Collections.Generic;
using Input;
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
    public float honey;
    public float resin;
    public float water;
    public float glue;
    public float pollen;
    public float nectar;
    public float food;

    public float Get(GameResource resource)
    {
        return resource switch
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
    }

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

    public bool Equals(PlayerResources other)
    {
        return Mathf.Approximately(honey, other.honey) &&
               Mathf.Approximately(resin, other.resin) &&
               Mathf.Approximately(water, other.water) &&
               Mathf.Approximately(glue, other.glue) &&
               Mathf.Approximately(pollen, other.pollen) &&
               Mathf.Approximately(nectar, other.nectar) &&
               Mathf.Approximately(food, other.food);
    }

    public bool IsEmpty()
    {
        return Mathf.Approximately(honey, 0f) &&
               Mathf.Approximately(resin, 0f) &&
               Mathf.Approximately(water, 0f) &&
               Mathf.Approximately(glue, 0f) &&
               Mathf.Approximately(pollen, 0f) &&
               Mathf.Approximately(nectar, 0f) &&
               Mathf.Approximately(food, 0f);
    }

    public override string ToString()
    {
        return
            $"Honey: {honey}, Resin: {resin}, Water: {water}, Glue: {glue}, Pollen: {pollen}, Nectar: {nectar}, Food: {food}";
    }
}

public class ResourcesManager : NetworkBehaviour
{
    private const float ConsumeEpsilon = 0.0001f;

    private readonly Dictionary<ulong, int> _clientToSlot = new();

    private readonly NetworkVariable<PlayerResources> _res0 = new();
    private readonly NetworkVariable<PlayerResources> _res1 = new();
    private readonly NetworkVariable<PlayerResources> _res2 = new();
    private readonly NetworkVariable<PlayerResources> _res3 = new();

    private NetworkVariable<PlayerResources>[] _networkedPlayerResources;
    public static ResourcesManager Instance { get; private set; }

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

    // This object outlives the session, so slots may still hold values from the last one.
    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;

        for (var slot = 0; slot < _networkedPlayerResources.Length; slot++)
            if (!_clientToSlot.ContainsValue(slot))
                _networkedPlayerResources[slot].Value = default;
    }

    public void ResetForNewSession()
    {
        _clientToSlot.Clear();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame &&
            InputManager.Instance.Game.enabled)
            Gain(GameResource.Honey, 10);
    }

    private void InitializeResources()
    {
        _networkedPlayerResources = new[] { _res0, _res1, _res2, _res3 };

        for (var i = 0; i < _networkedPlayerResources.Length; i++)
        {
            var slotIndex = i;
            _networkedPlayerResources[i].OnValueChanged += (_, next) =>
            {
                // A slot nobody owns must not be saved: the lookup would fall back to id 0, the host.
                if (_clientToSlot.ContainsValue(slotIndex))
                    OnResourceValueChange(GetClientIdFromSlot(slotIndex), next);
            };
        }
    }

    private ulong GetClientIdFromSlot(int slot)
    {
        foreach (var kvp in _clientToSlot)
            if (kvp.Value == slot)
                return kvp.Key;
        return 0;
    }

    private void OnResourceValueChange(ulong playerId, PlayerResources resources)
    {
        SaveResourcesData(playerId, resources);
    }

    private void SaveResourcesData(ulong playerId, PlayerResources resources)
    {
        if (NetworkManager == null || NetworkManager.LocalClientId != playerId)
            return;

        if (GameManager.Instance != null && GameManager.Instance.currentGameData != null)
            GameManager.Instance.currentGameData.playerResources = resources;
    }

    public PlayerResources GetTotalResources()
    {
        var totalResources = new PlayerResources();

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

        return totalResources;
    }

    public void RegisterPlayer(ulong clientId, PlayerResources resources)
    {
        if (!IsServer) return;

        _clientToSlot[clientId] = GetNextFreeSlot();

        if (!_clientToSlot.TryGetValue(clientId, out var slot))
        {
            Debug.LogWarning($"[ResourcesManager] RegisterPlayer: failed to get slot for client {clientId}");
            return;
        }

        var resourcesToAssign = resources.IsEmpty() ? default : resources;

        Debug.Log($"[Risorse] Risorse del giocatore {clientId} caricate.");

        _networkedPlayerResources[slot].Value = resourcesToAssign;
    }

    public void UnregisterPlayer(ulong clientId)
    {
        if (!IsServer) return;
        if (!_clientToSlot.TryGetValue(clientId, out var slot)) return;

        _networkedPlayerResources[slot].Value = default;
        _clientToSlot.Remove(clientId);
    }

    private int GetNextFreeSlot()
    {
        var usedSlots = new HashSet<int>(_clientToSlot.Values);
        for (var i = 0; i < 4; i++)
            if (!usedSlots.Contains(i))
                return i;

        throw new Exception("Session is full");
    }

    public float GetResource(ulong clientId, GameResource resource)
    {
        if (!_clientToSlot.TryGetValue(clientId, out var slot)) return 0;
        return _networkedPlayerResources[slot].Value.Get(resource);
    }

    public float GetTotalResource(GameResource resource)
    {
        float total = 0;
        foreach (var resources in _networkedPlayerResources)
            total += resources.Value.Get(resource);
        return total;
    }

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

        if (_clientToSlot.Count == 0)
            return;

        foreach (var slot in _clientToSlot.Values)
        {
            var current = _networkedPlayerResources[slot].Value;
            current.Set(resource, current.Get(resource) + amount / _clientToSlot.Count);
            _networkedPlayerResources[slot].Value = current;
        }
    }

    public bool Consume(GameResource resource, float amount)
    {
        if (amount < 0)
        {
            Debug.LogWarning($"[ResourcesManager] Consume: amount must be positive. Given: {amount}");
            return false;
        }

        if (GetTotalResource(resource) < amount)
        {
            Debug.LogWarning(
                $"[ResourcesManager] Consume: not enough {resource}. Required: {amount}, Available: {GetTotalResource(resource)}");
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
        if (availablePlayerSlots.Count == 0 || amount <= ConsumeEpsilon)
            return;

        float unpaidResAmount = 0;
        List<int> newAvailablePlayerSlots = new();
        var share = amount / availablePlayerSlots.Count;

        foreach (var slot in availablePlayerSlots)
        {
            var current = _networkedPlayerResources[slot].Value;
            var newValue = current.Get(resource) - share;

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

        if (unpaidResAmount > ConsumeEpsilon)
            ConsumeRecursive(resource, unpaidResAmount, newAvailablePlayerSlots);
    }
}