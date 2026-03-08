using System.Collections.Generic;
using UnityEngine;

namespace UI.LoadingScreen
{
    [CreateAssetMenu(fileName = "LoadingTipsData", menuName = "ScriptableObjects/LoadingTipsData")]
    public class LoadingTipsData : ScriptableObject
    {
        [TextArea(2, 4)]
        public List<string> tips = new ();

        /// <summary>Returns a random tip, or an empty string if the list is empty.</summary>
        public string GetRandom()
        {
            if (tips == null || tips.Count == 0) return string.Empty;
            
            return tips[Random.Range(0, tips.Count)];
        }
    }
}