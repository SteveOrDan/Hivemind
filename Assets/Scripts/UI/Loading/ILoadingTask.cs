namespace UI.Loading
{
    public interface ILoadingTask
    {
        float Progress { get; }
        
        bool IsDone { get; }
    }
}

