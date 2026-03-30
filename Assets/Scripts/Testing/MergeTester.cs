using System.Collections.Generic;
using Building;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

namespace Testing
{
    public class MergeTester : MonoBehaviour
    {
        [SerializeField] private Tilemap tilemapA;
        [SerializeField] private Tilemap tilemapB;
        
        [SerializeField] private Transform gridParent;
        
        [SerializeField] private TileBase cellTile;

        private void Awake()
        {
            tilemapA.CompressBounds();
            foreach (var cell in tilemapA.cellBounds.allPositionsWithin)
            {
                if (tilemapA.HasTile(cell))
                {
                    TestRoundTrip(cell);
                }
            }
        }

        private void Update()
        {
            if (Keyboard.current.mKey.wasPressedThisFrame)
            {
                Merge();
            }
        }

        private void Merge()
        {
            HiveRoomData roomA = new HiveRoomData
            {
                cellPositions = new List<Vector2Int>()
            };
            HiveRoomData roomB = new HiveRoomData
            {
                cellPositions = new List<Vector2Int>()
            };
            
            List<HiveRoomData> roomsA = new List<HiveRoomData> {roomA};
            List<HiveRoomData> roomsB = new List<HiveRoomData> {roomB};
            
            tilemapA.CompressBounds();
            tilemapB.CompressBounds();

            foreach (var cell in tilemapA.cellBounds.allPositionsWithin)
            {
                if (tilemapA.HasTile(cell))
                {
                    roomA.cellPositions.Add(new Vector2Int(cell.x, cell.y));
                }
            }
            
            foreach (var cell in tilemapB.cellBounds.allPositionsWithin)
            {
                if (tilemapB.HasTile(cell))
                {
                    roomB.cellPositions.Add(new Vector2Int(cell.x, cell.y));
                }
            }
            
            HiveData hiveA = new HiveData
            {
                id = "HiveA",
                name = "Hive A",
                rooms = roomsA
            };
            
            HiveData hiveB = new HiveData
            {
                id = "HiveB",
                name = "Hive B",
                rooms = roomsB
            };
            
            var hivesToFlatten = new List<(HiveData, Vector2Int)>
            {
                (hiveA, Vector2Int.zero)
            };

            HiveData worldHive = HiveMerger.FlattenHives(hivesToFlatten);
            Vector2Int offset = HiveMerger.FindTranslation(worldHive, hiveB);
            
            foreach (HiveRoomData room in hiveB.rooms)
            {
                Tilemap newTilemap = TilemapFactory.Create(gridParent, "Merge", 0);

                foreach (Vector2Int cell in room.cellPositions)
                {
                    BuildCell(cell, newTilemap, offset);
                }
            }
            
            TestShapePreserved(hiveB, offset);
            
            tilemapB.gameObject.SetActive(false);
        }
        
        private void BuildCell(Vector2Int position, Tilemap targetTilemap, Vector2Int axialOffset)
        {
            Vector2Int cellPosition = HiveMerger.AxialToOddQ(HiveMerger.OddQToAxial(position) + axialOffset);
            // Vector2Int cellPosition = HiveMerger.OddQToAxial(position) + axialOffset;
            
            targetTilemap.SetTile(new Vector3Int(cellPosition.x, cellPosition.y, 0), cellTile);
        }
        
        void TestRoundTrip(Vector3Int cell)
        {
            Vector2Int c = (Vector2Int)cell;
            
            Vector2Int axial = HiveMerger.OddQToAxial(c);
            Vector2Int back  = HiveMerger.AxialToOddQ(axial);

            if (back != c)
                Debug.LogError($"ROUNDTRIP FAIL: {c} -> {axial} -> {back}");
        }
        
        void TestShapePreserved(HiveData hive, Vector2Int offset)
        {
            var axialCells = new List<Vector2Int>();

            foreach (var room in hive.rooms)
            foreach (var c in room.cellPositions)
                axialCells.Add(HiveMerger.OddQToAxial(c));

            // compute pairwise distances before and after translation
            for (int i = 0; i < axialCells.Count; i++)
            for (int j = i+1; j < axialCells.Count; j++)
            {
                var before = axialCells[i] - axialCells[j];
                var after  = (axialCells[i] + offset) - (axialCells[j] + offset);

                if (before != after)
                    Debug.LogError("AXIAL DISTANCE CHANGED!");
            }
        }
    }
}