using System;
using System.Collections;
using SaveAndLoad;
using UnityEngine;
using UnityEngine.Tilemaps;

public class HiveLoader : MonoBehaviour
{
    [SerializeField] private TileBase cellTile;
 
    public float InitProgress { get; private set; }
    public bool IsInitialized { get; private set; }

    public void Load(HiveData hiveData, Tilemap targetTilemap, Action onComplete = null)
    {
        StartCoroutine(BuildHive(hiveData, targetTilemap, onComplete));
    }

    private IEnumerator BuildHive(HiveData hiveData, Tilemap targetTilemap, Action onComplete)
    {
        InitProgress = 0f;
        IsInitialized = false;

        int total = hiveData.cellPositions.Count;

        for (int i = 0; i < total; i++)
        {
            BuildCell(hiveData.cellPositions[i], targetTilemap);

            InitProgress = (float)(i + 1) / total;

            if (i % 10 == 0)
                yield return null;
        }

        IsInitialized = true;
        onComplete?.Invoke();
    }

    private void BuildCell(Vector2Int position, Tilemap targetTilemap)
    {
        targetTilemap.SetTile(new Vector3Int(position.x, position.y, 0), cellTile);
    }
}