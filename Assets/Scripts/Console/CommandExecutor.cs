using System;
using Console.Database;
using Console.Output;
using UnityEngine;

namespace Console
{
    public class CommandExecutor
    {
        private readonly CommandRegistry _registry;
        private CommandPermission _currentPermission = CommandPermission.Default;

        public CommandExecutor(CommandRegistry registry)
        {
            _registry = registry;
        }

        public void SetPermission(CommandPermission level)
        {
            _currentPermission = level;
        }

        public ConsoleOutputData Execute(string rawInput)
        {
            var parsed = CommandParser.Tokenize(rawInput);
            if (!parsed.Success)
                return ConsoleOutput.Error(parsed.Error);

            if (!_registry.TryGet(parsed.CommandName, out var cmd))
                return ConsoleOutput.Error(
                    $"Unknown command '{parsed.CommandName}'. Type 'help' for a list.");

            if (cmd.Data.permission > _currentPermission)
                return ConsoleOutput.Error(
                    $"Insufficient permission for '{cmd.Data.commandName}'. " +
                    $"Required: {cmd.Data.permission}.");

            if (!CommandParser.TryCoerceArgs(
                    parsed.RawArgs, cmd.Parameters,
                    out var coercedArgs, out var argError))
                return ConsoleOutput.Error($"{argError}\nUsage: {cmd.Signature}");

            try
            {
                var returnValue = cmd.Invoke(coercedArgs);
                if (returnValue is string s && !string.IsNullOrEmpty(s))
                    return ConsoleOutput.Info(s);

                return ConsoleOutput.Success($"Executed '{cmd.Data.commandName}'.");
            }
            catch (Exception ex)
            {
                var inner = ex.InnerException ?? ex;
                Debug.LogException(inner);
                return ConsoleOutput.Error($"Runtime error in '{cmd.Data.commandName}': {inner.Message}");
            }
        }
    }
}