using System.Text;
using UnityEngine;

namespace Console.Database
{
    public class ConsoleBuiltInCommands : IConsoleCommandTarget
    {
        private readonly CommandRegistry _registry;
        private readonly System.Action _onClear;

        public ConsoleBuiltInCommands(CommandRegistry registry, System.Action onClear)
        {
            _registry = registry;
            _onClear = onClear;
        }

        [ConsoleCommand("/help", "Lists all available commands.")]
        private string Help()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Available commands:");
            
            foreach (var cmd in _registry.GetAll())
            {
                sb.AppendLine($"  {cmd.Signature,-30} {cmd.Data.description}");
            }
            
            return sb.ToString();
        }

        [ConsoleCommand("/clear", "Clears the console output.")]
        private void Clear() => _onClear?.Invoke();

        [ConsoleCommand("/quit", "Quits the application.")]
        private static void Quit() => Application.Quit();
    }
}