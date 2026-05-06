using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    [CreateAssetMenu(fileName = "FurnitureDefinition", menuName = "Scriptable Objects/Furniture Definition")]
    public class FurnitureDefinitionScrObj : ScriptableObject
    {
        [Header("Identification")]
        
        [Tooltip("Unique identifier used for saving/loading.")]
        public string id;
        
        [Tooltip("Display name shown in UI.")]
        public string furnitureName;
        
        [Header("Rendering")]

        [Tooltip("Sprite rendered at the pivot position when placed.")]
        public Sprite sprite;

        [Tooltip("Footprint in axial (q,r) offsets from the pivot cell. See class summary for directions.")]
        public List<Vector2Int> footprint = new();

        [Tooltip("Allow 60-degree rotation steps with R key.")]
        public bool canRotate;

        [Tooltip("Allow horizontal mirror with M key.")]
        public bool canMirror;
        
        [Header("Stats")]
        
        [Tooltip("Production speed buff applied to workbenches in the same room.\n" +
                 "For example, a value of 0.1 means a 10% increase in production speed.")]
        public float productionSpeedPercentageBuff;

        [Tooltip("Maximum distance to buff workbenches in range")]
        public float buffRange;
        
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