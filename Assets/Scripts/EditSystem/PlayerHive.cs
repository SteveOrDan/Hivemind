using System.Collections.Generic;
using EditSystem.CellEditMode;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace EditSystem
{
    public class PlayerHive : MonoBehaviour
    {
        private static readonly Dictionary<PlayerNumTag, Color> PlayerToSlotColors = new()
        {
            { PlayerNumTag.P1, new Color(0f, 0.5f, 1f, 0.5f) },
            { PlayerNumTag.P2, new Color(0.1f, 0.9f, 0.1f, 0.5f) },
            { PlayerNumTag.P3, new Color(0.9f, 0.2f, 0.9f, 0.5f) },
            { PlayerNumTag.P4, new Color(0.9f, 0.8f, 0f, 0.5f) }
        };
        
        private static readonly Dictionary<PlayerNumTag, Color> PlayerToTileColors = new()
        {
            { PlayerNumTag.P1, Color.white },
            { PlayerNumTag.P2, new Color(0.8f, 1f, 0.85f, 1f) },
            { PlayerNumTag.P3, new Color(1f, 0.8f, 1f, 1f) },
            { PlayerNumTag.P4, new Color(1f, 1f, 0.75f, 1f) }
        };
        
        private Color _tileColor = Color.white;
        public Color TileColor => _tileColor;

        public Transform roomsParent;
        public Tilemap availableTilemap;
        public Tilemap previewTilemap;
        public Tilemap deletionTilemap;

        public void ClearHive()
        {
            foreach (Transform child in roomsParent.transform) Destroy(child.gameObject);

            availableTilemap.ClearAllTiles();
            previewTilemap.ClearAllTiles();
            deletionTilemap.ClearAllTiles();
        }

        public void SetPlayerNumTag(PlayerNumTag playerNumTag)
        {
            previewTilemap.color = PlayerToSlotColors[playerNumTag];

            _tileColor = PlayerToTileColors[playerNumTag];
            ApplyTileColorToRooms();
        }

        // Tint every already-built room tilemap with this player's hue.
        public void ApplyTileColorToRooms()
        {
            if (roomsParent == null) return;
            foreach (var tm in roomsParent.GetComponentsInChildren<Tilemap>(true))
                tm.color = _tileColor;
        }
    }
}