using UnityEngine;

namespace UI.Loading
{
    public class AsyncOperationTask : ILoadingTask
    {
        private AsyncOperation _operation;

        public float Progress => _operation != null ? _operation.progress : 0f;
        public bool IsDone => _operation != null && _operation.isDone;

        public AsyncOperationTask(AsyncOperation operation)
        {
            _operation = operation;
        }
    }
}

