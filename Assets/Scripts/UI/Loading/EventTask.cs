using UnityEngine.Events;

namespace UI.Loading
{
    public class EventTask : ILoadingTask
    {
        public float Progress { get; private set; }
        public bool IsDone { get; private set; }

        public EventTask(UnityEvent unityEvent)
        {
            Progress = 0f;
            IsDone = false;

            if (unityEvent != null)
            {
                unityEvent.AddListener(OnEventFired);
            }
            else
            {
                Complete();
            }
        }

        private void OnEventFired()
        {
            Complete();
        }

        public void Complete()
        {
            Progress = 1f;
            IsDone = true;
        }
    }
}

