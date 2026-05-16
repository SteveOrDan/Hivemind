using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EditSystem.NurseryEditMode
{
    [CreateAssetMenu(fileName = "NurseryDefinition", menuName = "Scriptable Objects/Nursery Definition")]
    public class NurseryDefinitionScrObj : ScriptableObject
    {
        [Header("Identification")] 
        [Tooltip("Unique identifier used for saving/loading.")]
        public string id;

        [Tooltip("Display name shown in UI.")] 
        public string nurseryName = "Nursery";

        [Header("Rendering")] 
        [Tooltip("Sprite rendered at the pivot position when placed.")]
        public Sprite sprite;

        [Tooltip("Footprint in axial (q,r) offsets from the pivot cell. See class summary for directions.")]
        public List<Vector2Int> footprint = new();

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(id))
            {
                id = GUID.Generate().ToString();
                EditorUtility.SetDirty(this);
            }
        }
#endif
    }
}