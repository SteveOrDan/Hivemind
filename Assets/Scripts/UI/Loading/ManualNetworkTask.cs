using UnityEngine;

namespace UI.Loading
{
    public class ManualNetworkTask : ILoadingTask
    {
        public float Progress { get; private set; }
        public bool IsDone { get; private set; }

        public void UpdateProgress(float newProgress)
        {
            Progress = Mathf.Clamp01(newProgress);
        }

        public void Complete()
        {
            Progress = 1f;
            IsDone = true;
        }
    }
}
