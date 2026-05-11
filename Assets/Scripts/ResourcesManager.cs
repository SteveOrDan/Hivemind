using System;
using System.Collections.Generic;
using TMPro;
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

    public bool IsEmpty() =>
        Mathf.Approximately(honey, 0f) &&
        Mathf.Approximately(resin, 0f) &&
        Mathf.Approximately(water, 0f) &&
        Mathf.Approximately(glue, 0f) &&
        Mathf.Approximately(pollen, 0f) &&
        Mathf.Approximately(nectar, 0f) &&
        Mathf.Approximately(food, 0f);

    public override string ToString()
    {
        return $"Honey: {honey}, Resin: {resin}, Water: {water}, Glue: {glue}, Pollen: {pollen}, Nectar: {nectar}, Food: {food}";
    }
}

public class ResourcesManager : NetworkBehaviour
{
    public static ResourcesManager Instance { get; private set; }

    [Header("Starting Resources")]
    [SerializeField] private float honey = 1000f;
    [SerializeField] private float resin = 1000f;
    [SerializeField] private float water = 1000f;
    [SerializeField] private float glue = 1000f;
    [SerializeField] private float pollen = 1000f;
    [SerializeField] private float nectar = 1000f;
    [SerializeField] private float food = 1000f;

    [Header("Resource Texts")]
    [SerializeField] private TextMeshProUGUI honeyText;
    [SerializeField] private TextMeshProUGUI resinText;
    [SerializeField] private TextMeshProUGUI waterText;
    [SerializeField] private TextMeshProUGUI glueText;
    [SerializeField] private TextMeshProUGUI pollenText;
    [SerializeField] private TextMeshProUGUI nectarText;
    [SerializeField] private TextMeshProUGUI foodText;

    private readonly NetworkVariable<PlayerResources> _res0 = new();
    private readonly NetworkVariable<PlayerResources> _res1 = new();
    private readonly NetworkVariable<PlayerResources> _res2 = new();
    private readonly NetworkVariable<PlayerResources> _res3 = new();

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

    private void Start()
    {
        RefreshResourcesUI();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            Gain(GameResource.Honey, 10);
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
        RefreshResourcesUI();
        SaveResourcesData(playerId, resources);
    }

    private void SaveResourcesData(ulong playerId, PlayerResources resources)
    {
        if (NetworkManager == null || NetworkManager.LocalClientId != playerId)
            return;

        if (GameManager.Instance != null && GameManager.Instance.currentGameData != null)
            GameManager.Instance.currentGameData.playerResources = resources;
    }

    private PlayerResources BuildTotalResources()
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

        return totalResources;
    }

    private PlayerResources GetStartingResources()
    {
        return new PlayerResources
        {
            honey = honey,
            resin = resin,
            water = water,
            glue = glue,
            pollen = pollen,
            nectar = nectar,
            food = food
        };
    }

    private void RefreshResourcesUI()
    {
        UpdateAllResourcesUI(BuildTotalResources());
    }

    private TextMeshProUGUI GetText(GameResource resource)
    {
        return resource switch
        {
            GameResource.Honey => honeyText,
            GameResource.Resin => resinText,
            GameResource.Water => waterText,
            GameResource.Glue => glueText,
            GameResource.Pollen => pollenText,
            GameResource.Nectar => nectarText,
            GameResource.Food => foodText,
            _ => null
        };
    }

    private void UpdateAllResourcesUI(PlayerResources resources)
    {
        UpdateResourceText(GameResource.Honey, resources.honey);
        UpdateResourceText(GameResource.Resin, resources.resin);
        UpdateResourceText(GameResource.Water, resources.water);
        UpdateResourceText(GameResource.Glue, resources.glue);
        UpdateResourceText(GameResource.Pollen, resources.pollen);
        UpdateResourceText(GameResource.Nectar, resources.nectar);
        UpdateResourceText(GameResource.Food, resources.food);
    }

    private void UpdateResourceText(GameResource resource, float amount)
    {
        TextMeshProUGUI targetText = GetText(resource);
        if (targetText != null)
            targetText.text = Mathf.FloorToInt(amount).ToString();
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

        PlayerResources resourcesToAssign = resources.IsEmpty() ? GetStartingResources() : resources;

        Debug.Log($"[ResourcesManager] Registered player {clientId} in slot {slot} with resources: {resourcesToAssign}");

        _networkedPlayerResources[slot].Value = resourcesToAssign;
        RefreshResourcesUI();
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
            PlayerResources current = _networkedPlayerResources[slot].Value;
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
        if (availablePlayerSlots.Count == 0 || _clientToSlot.Count == 0)
            return;

        float unpaidResAmount = 0;
        List<int> newAvailablePlayerSlots = new();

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
            ConsumeRecursive(resource, unpaidResAmount, newAvailablePlayerSlots);
    }
}
