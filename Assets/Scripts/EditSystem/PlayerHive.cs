using System.Collections.Generic;
using EditSystem.CellEditMode;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace EditSystem
{
    public class PlayerHive : MonoBehaviour
    {
        public Transform roomsParent;
        public Tilemap availableTilemap;
        public Tilemap previewTilemap;
        public Tilemap deletionTilemap;

        private static readonly Dictionary<PlayerNumTag, Color> PlayerToSlotColors = new()
        {
            {PlayerNumTag.P1, new Color(0f, 0.5f, 1f, 0.5f)},
            {PlayerNumTag.P2, new Color(0.1f, 0.9f, 0.1f, 0.5f)},
            {PlayerNumTag.P3, new Color(0.9f, 0.2f, 0.9f, 0.5f)},
            {PlayerNumTag.P4, new Color(0.9f, 0.8f, 0f, 0.5f)},
        };
        
        public void ClearHive()
        {
            foreach (Transform child in roomsParent.transform)
            {
                Destroy(child.gameObject);
            }
            
            availableTilemap.ClearAllTiles();
            previewTilemap.ClearAllTiles();
            deletionTilemap.ClearAllTiles();
        }

        public void SetPlayerNumTag(PlayerNumTag playerNumTag)
        {
            previewTilemap.color = PlayerToSlotColors[playerNumTag];
        }
    }
}