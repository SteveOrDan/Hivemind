namespace Console.Output
{
    public struct ConsoleOutputData
    {
        public readonly string Text;
        public readonly ConsoleOutputType Type;

        public ConsoleOutputData(string text, ConsoleOutputType type)
        {
            Text = text;
            Type = type;
        }
    }
}