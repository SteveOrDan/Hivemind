using System;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Console.Database
{
    [Serializable]
    public struct CommandEntry
    {
        [Header("Identity")]
        public string commandName;
        public string description;
        public string usage;
        public CommandPermission permission;

        [Header("Reflection Data — set by scanner, do not edit manually")]
        public string assemblyName;
        public string declaringTypeName;
        public string methodName;
        public string[] parameterTypeNames;

#if UNITY_EDITOR
        public void PopulateFrom(ConsoleCommandAttribute attr, MethodInfo method)
        {
            commandName = attr.Name;
            description = attr.Description;
            usage = attr.Usage;
            permission = attr.Permission;
            
            assemblyName = method.DeclaringType!.Assembly.GetName().Name;
            declaringTypeName = method.DeclaringType.FullName;
            methodName = method.Name;
            parameterTypeNames = method.GetParameters()
                .Select(p => p.ParameterType.AssemblyQualifiedName)
                .ToArray();
        }
#endif
    }
}