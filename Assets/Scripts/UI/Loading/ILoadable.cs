namespace UI.Loading
{
    public interface ILoadable
    {
        float InitProgress { get; }
        bool IsInitialized { get; }
        void Reset();
    }
}