using UnityEngine;

namespace UI.Loading
{
    public class AsyncOperationTask : ILoadingTask
    {
        private readonly AsyncOperation _operation;

        public AsyncOperationTask(AsyncOperation operation)
        {
            _operation = operation;
        }

        public float Progress => _operation != null ? _operation.progress : 0f;
        public bool IsDone => _operation != null && _operation.isDone;
    }
}