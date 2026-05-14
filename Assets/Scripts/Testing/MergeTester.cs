using System.Collections.Generic;
using EditSystem;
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
                if (tilemapA.HasTile(cell))
                    TestRoundTrip(cell);
        }

        private void Update()
        {
            if (Keyboard.current.mKey.wasPressedThisFrame) Merge();
        }

        private void Merge()
        {
            var roomA = new HiveRoomData
            {
                cellPositions = new List<Vector2Int>()
            };
            var roomB = new HiveRoomData
            {
                cellPositions = new List<Vector2Int>()
            };

            var roomsA = new List<HiveRoomData> { roomA };
            var roomsB = new List<HiveRoomData> { roomB };

            tilemapA.CompressBounds();
            tilemapB.CompressBounds();

            foreach (var cell in tilemapA.cellBounds.allPositionsWithin)
                if (tilemapA.HasTile(cell))
                    roomA.cellPositions.Add(new Vector2Int(cell.x, cell.y));

            foreach (var cell in tilemapB.cellBounds.allPositionsWithin)
                if (tilemapB.HasTile(cell))
                    roomB.cellPositions.Add(new Vector2Int(cell.x, cell.y));

            var hiveA = new HiveData
            {
                rooms = roomsA
            };

            var hiveB = new HiveData
            {
                rooms = roomsB
            };

            var hivesToFlatten = new List<(HiveData, Vector2Int)>
            {
                (hiveA, Vector2Int.zero)
            };

            var worldHive = HiveMerger.FlattenHives(hivesToFlatten);
            var offset = HiveMerger.FindTranslation(worldHive, hiveB);

            foreach (var room in hiveB.rooms)
            {
                var newTilemap = TilemapFactory.Create(gridParent, "Merge", 0);

                foreach (var cell in room.cellPositions) BuildCell(cell, newTilemap, offset);
            }

            TestShapePreserved(hiveB, offset);

            tilemapB.gameObject.SetActive(false);
        }

        private void BuildCell(Vector2Int position, Tilemap targetTilemap, Vector2Int axialOffset)
        {
            var cellPosition = HexGrid.AxialToOddQ(HexGrid.OddQToAxial(position) + axialOffset);
            // Vector2Int cellPosition = HiveMerger.OddQToAxial(position) + axialOffset;

            targetTilemap.SetTile(new Vector3Int(cellPosition.x, cellPosition.y, 0), cellTile);
        }

        private void TestRoundTrip(Vector3Int cell)
        {
            var c = (Vector2Int)cell;

            var axial = HexGrid.OddQToAxial(c);
            var back = HexGrid.AxialToOddQ(axial);

            if (back != c)
                Debug.LogError($"ROUNDTRIP FAIL: {c} -> {axial} -> {back}");
        }

        private void TestShapePreserved(HiveData hive, Vector2Int offset)
        {
            var axialCells = new List<Vector2Int>();

            foreach (var room in hive.rooms)
            foreach (var c in room.cellPositions)
                axialCells.Add(HexGrid.OddQToAxial(c));

            // compute pairwise distances before and after translation
            for (var i = 0; i < axialCells.Count; i++)
            for (var j = i + 1; j < axialCells.Count; j++)
            {
                var before = axialCells[i] - axialCells[j];
                var after = axialCells[i] + offset - (axialCells[j] + offset);

                if (before != after)
                    Debug.LogError("AXIAL DISTANCE CHANGED!");
            }
        }
    }
}