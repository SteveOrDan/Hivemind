using System;
using Console.Database;

namespace Console
{
    [AttributeUsage(AttributeTargets.Method)]
    public class ConsoleCommandAttribute : Attribute
    {
        public ConsoleCommandAttribute(
            string name,
            string description = "",
            string usage = "",
            CommandPermission permission = CommandPermission.Default)
        {
            Name = name.ToLower();
            Description = description;
            Usage = usage;
            Permission = permission;
        }

        public string Name { get; }
        public string Description { get; }
        public string Usage { get; }
        public CommandPermission Permission { get; }
    }
}