using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    [CreateAssetMenu(fileName = "WorkbenchDefinition", menuName = "Scriptable Objects/Workbench Definition")]
    public class WorkbenchDefinitionScrObj : ScriptableObject
    {
        [Tooltip("Unique identifier used for saving/loading.")]
        public string id;
        
        [Tooltip("Display name shown in UI.")]
        public string workbenchName;

        [Tooltip("Sprite rendered at the pivot position when placed.")]
        public Sprite sprite;

        [Tooltip("Footprint in axial (q,r) offsets from the pivot cell. See class summary for directions.")]
        public List<Vector2Int> footprint = new();

        [Tooltip("Allow 60-degree rotation steps with R key.")]
        public bool canRotate;

        [Tooltip("Allow horizontal mirror with M key.")]
        public bool canMirror;
        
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