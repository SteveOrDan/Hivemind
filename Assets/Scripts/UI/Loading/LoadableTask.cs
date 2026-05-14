namespace UI.Loading
{
    public class LoadableTask : ILoadingTask
    {
        private readonly ILoadable _loadable;

        public LoadableTask(ILoadable loadable)
        {
            _loadable = loadable;
            _loadable?.Reset();
        }

        public float Progress => _loadable != null ? _loadable.InitProgress : 0f;
        public bool IsDone => _loadable != null && _loadable.IsInitialized;
    }
}