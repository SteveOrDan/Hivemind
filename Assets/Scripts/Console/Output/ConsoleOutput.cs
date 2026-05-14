namespace Console.Output
{
    public static class ConsoleOutput
    {
        public static ConsoleOutputData Input(string msg)
        {
            return new ConsoleOutputData($"> {msg}", ConsoleOutputType.Input);
        }

        public static ConsoleOutputData Info(string msg)
        {
            return new ConsoleOutputData(msg, ConsoleOutputType.Info);
        }

        public static ConsoleOutputData Success(string msg)
        {
            return new ConsoleOutputData(msg, ConsoleOutputType.Success);
        }

        public static ConsoleOutputData Error(string msg)
        {
            return new ConsoleOutputData(msg, ConsoleOutputType.Error);
        }

        public static ConsoleOutputData System(string msg)
        {
            return new ConsoleOutputData(msg, ConsoleOutputType.System);
        }
    }
}