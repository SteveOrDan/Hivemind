using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SaveAndLoad;
using UI.Loading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

public class HiveLoader : MonoBehaviour, ILoadable
{
    public static HiveLoader Instance { get; private set; }
    
    [SerializeField] private TileBase cellTile;
    
    [SerializeField] private Transform gridParent;
    [SerializeField] private GameObject tilemapParentPrefab;
    [SerializeField] private Tilemap tilemapPrefab;

    private const int CellsBuiltPerFrame = 10;

    private Transform _ownHiveParent;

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
        int totalCells = data.Sum(d => d.hiveData.rooms.Count);
        int builtCells = 0;
        
        foreach (NetworkHiveData playerData in data)
        {
            // If the player already has a parent, destroy it and rebuild
            if (HiveRegistry.TryGet(playerData.playerId, out var existing) && existing.TilemapsParent != null)
                Destroy(existing.TilemapsParent.gameObject);
            
            Transform playerTilemapsParent = Instantiate(tilemapParentPrefab, gridParent).transform;
            playerTilemapsParent.position = playerData.offsetPosition;

            if (playerData.playerId == NetworkManager.Singleton.LocalClientId)
            {
                _ownHiveParent = playerTilemapsParent;
            }
            
            HiveRegistry.SetTilemapsParent(playerData.playerId, playerTilemapsParent);
            HiveRegistry.SetHiveData(playerData.playerId, playerData.hiveData);
            
            foreach (HiveRoomData room in playerData.hiveData.rooms)
            {
                Tilemap newTilemap = Instantiate(tilemapPrefab, playerTilemapsParent);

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
    }

    public void MoveOwnHiveParentTo(Vector3 worldOffset)
    {
        _ownHiveParent.position = worldOffset;
    }

    private void BuildCell(Vector2Int position, Tilemap targetTilemap)
    {
        targetTilemap.SetTile(new Vector3Int(position.x, position.y, 0), cellTile);
    }
}