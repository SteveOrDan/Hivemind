using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Console.Database
{
    public class CommandRegistry
    {
        // -------------------------------------------------------
        //  State
        // -------------------------------------------------------

        private readonly Dictionary<string, ResolvedCommand> _commands
            = new(StringComparer.OrdinalIgnoreCase);

        // Keyed by exact type — one registered instance per type
        private readonly Dictionary<Type, IConsoleCommandTarget> _targets = new();

        // -------------------------------------------------------
        //  Target registration
        // -------------------------------------------------------

        /// Registers a live instance as the invocation target for all instance
        /// commands declared on its type. Call this from Awake() or the constructor
        /// of any class that implements IConsoleCommandTarget.
        public void RegisterTarget(IConsoleCommandTarget target)
        {
            // TODO: Bruh. Also this is not multiplayer friendly
            var type = target.GetType();

            if (_targets.ContainsKey(type))
                Debug.LogWarning(
                    $"[Console] A target of type '{type.Name}' is already registered — overwriting.");

            _targets[type] = target;

            // Bind to any commands that were loaded before this target registered
            foreach (var cmd in _commands.Values)
                if (!cmd.Method.IsStatic && cmd.Method.DeclaringType == type)
                    cmd.SetTarget(target);
        }

        public void UnregisterTarget<T>() where T : IConsoleCommandTarget
        {
            _targets.Remove(typeof(T));
        }

        // -------------------------------------------------------
        //  Initialization
        // -------------------------------------------------------

        /// Primary init path — reads baked CommandEntry structs from the database.
        public void LoadFromDatabase(CommandDatabaseScrObj database)
        {
            foreach (var entry in database.Entries)
                try
                {
                    var method = ResolveMethod(entry);

                    // For instance methods, target will be bound later via RegisterTarget()
                    var target = method.IsStatic ? null : TryGetTarget(method.DeclaringType);
                    Register(new ResolvedCommand(entry, method, target));
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        $"[Console] Failed to load command '{entry.commandName}': {ex.Message}");
                }

            Debug.Log($"[Console] Registry ready. {_commands.Count} command(s) loaded.");
        }

        public void Unregister(string name)
        {
            _commands.Remove(name);
        }

        public bool TryGet(string name, out ResolvedCommand command)
        {
            return _commands.TryGetValue(name, out command);
        }

        public IEnumerable<ResolvedCommand> GetAll()
        {
            return _commands.Values.OrderBy(c => c.Data.commandName);
        }

        public IEnumerable<string> GetCompletions(string prefix)
        {
            return _commands.Keys
                .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .OrderBy(k => k);
        }

        private void Register(ResolvedCommand command)
        {
            if (_commands.ContainsKey(command.Data.commandName))
                Debug.LogWarning(
                    $"[Console] Duplicate command '{command.Data.commandName}' — overwriting.");

            _commands[command.Data.commandName] = command;
        }

        private IConsoleCommandTarget TryGetTarget(Type type)
        {
            // TODO: WTF bro? Not multiplayer friendly at all
            if (_targets.TryGetValue(type, out var target))
                return target;

            Debug.LogWarning(
                $"[Console] No registered target for type '{type.Name}'. " +
                $"Make sure '{type.Name}' implements IConsoleCommandTarget " +
                "and calls registry.RegisterTarget(this).");
            return null;
        }

        private static MethodInfo ResolveMethod(in CommandEntry data)
        {
            var assembly = Assembly.Load(data.assemblyName);
            if (assembly == null)
                throw new Exception($"Assembly not found: {data.assemblyName}");

            var type = assembly.GetType(data.declaringTypeName);
            if (type == null)
                throw new Exception($"Type not found: {data.declaringTypeName}");

            var paramTypes = data.parameterTypeNames
                .Select(n => Type.GetType(n) ?? ResolveTypeFromAllAssemblies(n))
                .ToArray();

            const BindingFlags flags =
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.Instance |
                BindingFlags.Static;

            var method = type.GetMethod(data.methodName, flags, null, paramTypes, null);
            if (method == null)
                throw new Exception(
                    $"Method not found: {data.declaringTypeName}.{data.methodName}" +
                    $"({string.Join(", ", data.parameterTypeNames)})");

            return method;
        }

        private static Type ResolveTypeFromAllAssemblies(string typeName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(typeName);
                if (t != null) return t;
            }

            throw new Exception($"Cannot resolve type: {typeName}");
        }

        public class ResolvedCommand
        {
            public ResolvedCommand(CommandEntry data, MethodInfo method, object target)
            {
                Data = data;
                Method = method;
                Parameters = method.GetParameters();
                Target = target;
            }

            public CommandEntry Data { get; }
            public MethodInfo Method { get; }
            public ParameterInfo[] Parameters { get; }
            public object Target { get; private set; }

            public string Signature => string.IsNullOrEmpty(Data.usage)
                ? Data.commandName
                : $"{Data.commandName} {Data.usage}";

            public void SetTarget(object target)
            {
                Target = target;
            }

            public object Invoke(object[] args)
            {
                return Method.Invoke(Target, args);
            }
        }
    }
}