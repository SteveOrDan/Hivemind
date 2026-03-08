namespace UI.LoadingScreen
{
    public interface ISceneInitializer
    {
        float InitProgress { get; }
        bool IsInitialized { get; }

        void Initialize();
    }
}