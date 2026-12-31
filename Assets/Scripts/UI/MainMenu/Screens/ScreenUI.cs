using UnityEngine;

namespace UI.MainMenu.Screens
{
    public abstract class ScreenUI : MonoBehaviour
    {
        public virtual void Open()
        {
            gameObject.SetActive(true);
        }

        /// Called by the screen's back or cancel button, and by Esc
        public virtual void Back()
        {
        }

        public virtual void Close()
        {
            gameObject.SetActive(false);
        }
    }
}