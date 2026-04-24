using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    [CreateAssetMenu(fileName = "WorkbenchDefinition", menuName = "Scriptable Objects/Workbench Definition")]
    public class WorkbenchDefinitionScrObj : ScriptableObject
    {
        [Header("Identification")]
        
        [Tooltip("Unique identifier used for saving/loading.")]
        public string id;
        
        [Tooltip("Display name shown in UI.")]
        public string workbenchName;
        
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
        
        [Tooltip("Type of resource produced.")]
        public HiveResource resourceProduced;
        
        [Tooltip("Amount of resource produced every second.")]
        public float productionPerSecond;
        
        [Tooltip("Required amount of workers required to produce resources.")]
        public int requiredWorkerAmount;
        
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