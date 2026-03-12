using UnityEngine;

namespace UI
{
    public class GameCanvasObj : MonoBehaviour
    {
        private void Awake()
        {
            GameManager.Instance.gameRoot = gameObject;
            gameObject.SetActive(false);
        }
    }
}