using System.Collections.Generic;
using UnityEngine;

namespace Console.Database
{
    [CreateAssetMenu(menuName = "Console/Command Database", fileName = "CommandDatabase")]
    public class CommandDatabaseScrObj : ScriptableObject
    {
        [SerializeField]
        private List<CommandEntry> entries = new();

        public IReadOnlyList<CommandEntry> Entries => entries;

#if UNITY_EDITOR
        public void ReplaceAll(List<CommandEntry> newEntries)
        {
            entries = newEntries;
            UnityEditor.EditorUtility.SetDirty(this);
        }

        public void Clear()
        {
            entries.Clear();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}