using System.Collections.Generic;
using Chat;
using Console.Database;
using Console.Output;
using UnityEngine.Events;

namespace Console
{
    public class ConsoleController : IConsoleCommandTarget
    {
        public readonly UnityEvent<ConsoleOutputData> OnOutput = new();
        public readonly UnityEvent OnClear = new();

        private readonly CommandRegistry _registry;
        private readonly CommandExecutor _executor;
        
        public readonly ChatHistory History = new();

        public ConsoleController(CommandDatabaseScrObj database)
        {
            _registry = new CommandRegistry();
            _executor = new CommandExecutor(_registry);

            _registry.LoadFromDatabase(database);
            
            var builtIns = new ConsoleBuiltInCommands(_registry, () => OnClear?.Invoke());
            _registry.RegisterTarget(builtIns);
        }

        public void Submit(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput)) return;

            Emit(ConsoleOutput.Input(rawInput));
            History.Add(rawInput);
            Emit(_executor.Execute(rawInput));
        }

        public IEnumerable<string> GetCompletions(string prefix)
            => _registry.GetCompletions(prefix);

        public void SetPermission(CommandPermission level)
            => _executor.SetPermission(level);

        private void Emit(ConsoleOutputData data) => OnOutput?.Invoke(data);
    }
}