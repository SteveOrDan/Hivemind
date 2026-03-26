using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Building;
using SaveAndLoad;
using UI.Loading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

public class HiveLoader : MonoBehaviour, ILoadable
{
    public static HiveLoader Instance { get; private set; }
    
    [SerializeField] private TileBase cellTile;
    
    [SerializeField] private Transform gridParent;
    [SerializeField] private PlayerHive playerHivePrefab;
    [SerializeField] private Tilemap tilemapPrefab;

    private const int CellsBuiltPerFrame = 10;

    private Transform _ownHiveParent;
    
    [HideInInspector] public UnityEvent onHiveLoaded;

    public float InitProgress { get; private set; }
    public bool IsInitialized { get; private set; }
    public void Reset()
    {
        InitProgress = 0f;
        IsInitialized = false;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        
        Reset();
    }
    
    private void Update()
    {
        if (Keyboard.current.pKey.wasPressedThisFrame)
        {
            HiveRegistry.DebugRegistry();
        }
    }

    public void Load(NetworkHiveData data)
    {
        Reset();
        StartCoroutine(BuildHives(new List<NetworkHiveData>{ data }));
    }

    public void LoadMultiple(List<NetworkHiveData> data)
    {
        Reset();
        StartCoroutine(BuildHives(data));
    }

    private IEnumerator BuildHives(List<NetworkHiveData> data)
    {
        int totalCells = data.Sum(d => d.hiveData.rooms.Sum(r => r.cellPositions.Count));
        int builtCells = 0;

        bool anyNewPlayer = false;

        foreach (NetworkHiveData playerData in data)
        {
            // Skip players that are already fully registered from a previous BuildHives call
            if (HiveRegistry.TryGet(playerData.playerId, out var existing) && existing.PlayerHive != null)
            {
                Debug.Log($"Skipping hive load for player {playerData.playerId}");
                continue;
            } 
            
            Debug.Log($"[HiveLoader.BuildHives] Loading hive for player {playerData.playerId}");

            anyNewPlayer = true;

            // Assign PlayerNumTag based on current registry size before inserting
            PlayerNumTag playerTag = (PlayerNumTag)HiveRegistry.GetAllPlayerIds().Count;

            PlayerHive playerHive = Instantiate(playerHivePrefab, gridParent);
            playerHive.transform.position = playerData.offsetPosition;
            playerHive.SetPlayerNumTag(playerTag);

            if (playerData.playerId == NetworkManager.Singleton.LocalClientId)
                _ownHiveParent = playerHive.transform;

            if (HiveRegistry.TryGet(playerData.playerId, out var newPlayerHive))
            {
                newPlayerHive.PlayerNumTag = playerTag;
                newPlayerHive.HiveData = playerData.hiveData;
                newPlayerHive.PlayerHive = playerHive;
            }
            else
            {
                HiveRegistry.HiveEntry entry = new(
                    playerNumTag: playerTag,
                    hiveData: playerData.hiveData,
                    playerHive: playerHive
                );

                HiveRegistry.Register(playerData.playerId, entry);
            }

            foreach (HiveRoomData room in playerData.hiveData.rooms)
            {
                Tilemap newTilemap = Instantiate(tilemapPrefab, playerHive.roomsParent);
                HiveRegistry.RegisterTilemap(newTilemap, playerData.playerId);

                foreach (Vector2Int cell in room.cellPositions)
                {
                    BuildCell(cell, newTilemap);
                    builtCells++;
                    InitProgress = (float)builtCells / totalCells;
                    if (builtCells % CellsBuiltPerFrame == 0)
                        yield return null;
                }
            }
        }

        IsInitialized = true;

        if (!anyNewPlayer) yield break;

        // First call: all hives loaded together at session start
        // Subsequent calls: a new player joined, register only their hive
        bool isFirstLoad = HiveRegistry.GetAllPlayerIds().Count == data.Count;
        if (isFirstLoad)
            BuildingSystemNetworked.Instance.OnHivesLoaded();
        else
            BuildingSystemNetworked.Instance.OnPlayerHiveAdded(data[^1].playerId);

        onHiveLoaded?.Invoke();
    }

    public void MoveOwnHiveParentTo(Vector3 worldOffset)
    {
        _ownHiveParent.position = worldOffset;
    }

    private void BuildCell(Vector2Int position, Tilemap targetTilemap)
    {
        targetTilemap.SetTile(new Vector3Int(position.x, position.y, 0), cellTile);
    }

    public void DestroyAllHives()
    {
        foreach (Transform child in gridParent.transform)
        {
            Destroy(child.gameObject);
        }
    }
}