using UnityEngine;
using UnityEngine.Tilemaps;

namespace EditSystem
{
    /// <summary>
    ///     Creates Tilemap GameObjects with a TilemapRenderer attached.
    ///     Used by both BuildingSystem and FurnitureSystem to avoid duplicating
    ///     the same setup code.
    /// </summary>
    public static class TilemapFactory
    {
        public static Tilemap Create(Transform parent, string goName, int sortingOrder)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            var tilemap = go.AddComponent<Tilemap>();
            tilemap.tileAnchor = Vector3.zero;
            var r = go.AddComponent<TilemapRenderer>();
            r.sortingLayerName = "Default";
            r.sortingOrder = sortingOrder;
            return tilemap;
        }
    }
}