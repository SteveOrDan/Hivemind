#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using Console;
using Console.Database;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    [CustomEditor(typeof(CommandDatabaseScrObj))]
    public class CommandDatabaseEditor : UnityEditor.Editor
    {
        private GUIStyle _scanButtonStyle;
        private GUIStyle _clearButtonStyle;

        private void EnsureStyles()
        {
            if (_scanButtonStyle != null) return;

            _scanButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize  = 13,
                fontStyle = FontStyle.Bold,
                normal    = { textColor = Color.white },
                hover     = { textColor = Color.cyan  },
            };

            _clearButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                normal    = { textColor = Color.white },
                hover   = { textColor = new Color(1f, 0.4f, 0.4f) },
            };
        }

        public override void OnInspectorGUI()
        {
            EnsureStyles();

            var database = (CommandDatabaseScrObj)target;

            EditorGUILayout.Space(4);

            var originalBg = GUI.backgroundColor;

            GUI.backgroundColor = new Color(0.2f, 0.6f, 1f);
            if (GUILayout.Button("Scan & Rebuild", _scanButtonStyle, GUILayout.Height(40)))
                ScanAndRebuild();

            EditorGUILayout.Space(5);

            GUI.backgroundColor = new Color(1f, 0.3f, 0.3f);
            if (GUILayout.Button("Clear Database", _clearButtonStyle, GUILayout.Height(30)))
            {
                if (EditorUtility.DisplayDialog(
                        "Clear Database",
                        "Are you sure you want to remove all baked commands?",
                        "Clear", "Cancel"))
                {
                    database.Clear();
                    AssetDatabase.SaveAssets();
                }
            }

            GUI.backgroundColor = originalBg;

            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox(
                $"{database.Entries.Count} command(s) currently baked.",
                database.Entries.Count > 0 ? MessageType.Info : MessageType.Warning);

            EditorGUILayout.Space(4);
            DrawDefaultInspector();
        }
        
        private void ScanAndRebuild()
        {
            var discovered = DiscoverCommands();
            var entries = new List<CommandEntry>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (attr, method) in discovered)
            {
                if (!seenNames.Add(attr.Name))
                {
                    Debug.LogWarning(
                        $"[Console] Duplicate command '{attr.Name}' " +
                        $"in {method.DeclaringType?.FullName} — skipping.");
                    continue;
                }

                var entry = new CommandEntry();
                entry.PopulateFrom(attr, method);
                entries.Add(entry);
            }

            CommandDatabaseScrObj database = (CommandDatabaseScrObj)target; 
            
            database.ReplaceAll(entries);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Console] Scan complete. {entries.Count} command(s) baked into database.");
        }

        private static List<(ConsoleCommandAttribute attr, MethodInfo method)> DiscoverCommands()
        {
            var results = new List<(ConsoleCommandAttribute, MethodInfo)>();

            const BindingFlags flags =
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.Instance |
                BindingFlags.Static;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                // Careful with assembly filtering: we can skip unrequired assemblies or only check specific ones
                // if (ShouldSkip(assembly)) continue;
                if (!ShouldCheck(assembly)) continue;

                foreach (var type in assembly.GetTypes())
                {
                    foreach (var method in type.GetMethods(flags))
                    {
                        var attr = method.GetCustomAttribute<ConsoleCommandAttribute>();
                        if (attr == null) continue;

                        bool valid = true;
                        foreach (var param in method.GetParameters())
                        {
                            if (CommandParser.IsSupportedType(param.ParameterType)) continue;

                            Debug.LogError(
                                $"[Console] Skipping '{attr.Name}': unsupported param type " +
                                $"'{param.ParameterType.Name}' in {type.Name}.{method.Name}");
                            valid = false;
                            break;
                        }

                        if (valid)
                        {
                            results.Add((attr, method));
                        }
                    }
                }
            }

            return results;
        }
        
        private static bool ShouldCheck(Assembly assembly)
        {
            var name = assembly.FullName;
            return name.StartsWith("Assembly-CSharp") ||
                   name.StartsWith("Assembly-CSharp-Editor");
        }
        
        private static bool ShouldSkip(Assembly assembly)
        {
            var name = assembly.FullName;
            return name.StartsWith("Unity") ||
                   name.StartsWith("System") ||
                   name.StartsWith("mscorlib") ||
                   name.StartsWith("Mono") ||
                   name.StartsWith("netstandard") ||
                   name.StartsWith("nunit");
        }
    }
}
#endif