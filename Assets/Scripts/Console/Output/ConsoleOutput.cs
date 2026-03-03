namespace Console.Output
{
    public static class ConsoleOutput
    {
        public static ConsoleOutputData Input(string msg)
            => new($"> {msg}", ConsoleOutputType.Input);

        public static ConsoleOutputData Info(string msg)
            => new(msg, ConsoleOutputType.Info);

        public static ConsoleOutputData Success(string msg)
            => new(msg, ConsoleOutputType.Success);

        public static ConsoleOutputData Error(string msg)
            => new(msg, ConsoleOutputType.Error);

        public static ConsoleOutputData System(string msg)
            => new(msg, ConsoleOutputType.System);
    }
}