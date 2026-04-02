using SaveAndLoad;
using UnityEngine;
using UnityEngine.UI;

namespace Testing
{
    public class SaveTesting : MonoBehaviour
    {
        [SerializeField] private Button saveButton;

        private void Start()
        {
            saveButton.onClick.AddListener(Save);
        }

        private void Save()
        {
            SaveAndLoadSystem.Service.SaveGameData(GameManager.Instance.currentGameData);
        }
    }
}
