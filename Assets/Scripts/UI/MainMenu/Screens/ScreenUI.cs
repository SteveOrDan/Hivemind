using UnityEngine;

namespace UI.MainMenu.Screens
{
    public abstract class ScreenUI : MonoBehaviour
    {
        public virtual void Open()
        {
            gameObject.SetActive(true);
        }

        public virtual void Close()
        {
            gameObject.SetActive(false);
        }
    }
}