using System.Collections.Generic;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.Tilemaps;

public class MergeTesting : MonoBehaviour
{
    [SerializeField] private Tilemap tilemapA;
    [SerializeField] private Tilemap tilemapB;
    
    private void Start()
    {
        List<HiveRoomData> roomDataA = new()
        {
            HiveRoomData.Create(tilemapA)
        };
        List<HiveRoomData> roomDataB = new()
        {
            HiveRoomData.Create(tilemapB)
        };
        
        HiveData dataA = HiveData.Create("id", "Hive name", roomDataA);
        HiveData dataB = HiveData.Create("id", "Hive name", roomDataB);
        
        Vector2Int cellOffset = HiveMerger.FindTranslation(dataA, dataB);
        Vector3 worldOffset = HiveMerger.CellToWorldOffset(cellOffset, tilemapA);

        Debug.Log($"Cell offset: {cellOffset}");
        Debug.Log($"World offset: {worldOffset}");
    }
}