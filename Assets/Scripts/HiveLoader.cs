using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Building;
using SaveAndLoad;
using UI.Loading;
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

    private const int CellsBuiltPerFrame = 25;
    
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
                continue;

            anyNewPlayer = true;

            // Assign PlayerNumTag based on current registry size before inserting
            PlayerNumTag playerTag = (PlayerNumTag)HiveRegistry.GetAllPlayerIds().Count;

            PlayerHive playerHive = Instantiate(playerHivePrefab, gridParent);
            playerHive.SetPlayerNumTag(playerTag);

            if (HiveRegistry.TryGet(playerData.playerId, out var newPlayerHive))
            {
                newPlayerHive.PlayerNumTag = playerTag;
                newPlayerHive.HiveData = playerData.hiveData;
                newPlayerHive.PlayerHive = playerHive;
                newPlayerHive.AxialOffset = playerData.axialOffset;
            }
            else
            {
                HiveRegistry.HiveEntry entry = new(
                    playerNumTag: playerTag,
                    hiveData: playerData.hiveData,
                    playerHive: playerHive,
                    axialOffset: playerData.axialOffset
                );

                HiveRegistry.Register(playerData.playerId, entry);
            }

            foreach (HiveRoomData room in playerData.hiveData.rooms)
            {
                Tilemap newTilemap = Instantiate(tilemapPrefab, playerHive.roomsParent);
                HiveRegistry.RegisterTilemap(newTilemap, playerData.playerId);

                foreach (Vector2Int cell in room.cellPositions)
                {
                    BuildCell(cell, newTilemap, playerData.axialOffset);
                    builtCells++;
                    InitProgress = (float)builtCells / totalCells;
                    if (builtCells % CellsBuiltPerFrame == 0)
                        yield return null;
                }
            }
        }

        IsInitialized = true;

        if (!anyNewPlayer) yield break;

        // TODO: Check because it doesn't make sense
        bool isFirstLoad = HiveRegistry.GetAllPlayerIds().Count == data.Count;
        if (isFirstLoad)
            BuildingSystemNetworked.Instance.OnHivesLoaded();
        else
            BuildingSystemNetworked.Instance.OnPlayerHiveAdded(data[^1].playerId);

        onHiveLoaded?.Invoke();
    }

    private void BuildCell(Vector2Int position, Tilemap targetTilemap, Vector2Int axialOffset)
    {
        Vector2Int cellPosition = HiveMerger.AxialToOddQ(HiveMerger.OddQToAxial(position) + axialOffset);
        
        targetTilemap.SetTile(new Vector3Int(cellPosition.x, cellPosition.y, 0), cellTile);
    }

    public void DestroyAllHives()
    {
        foreach (Transform child in gridParent.transform)
        {
            Destroy(child.gameObject);
        }
    }
}