using Building;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace UI
{
    public class CellDisplayer : MonoBehaviour
    {
        [SerializeField] private Grid roomGrid;
        [SerializeField] private Grid subGrid;
        
        [SerializeField] private TextMeshProUGUI roomCellText;
        [SerializeField] private TextMeshProUGUI furnitureCellText;

        private void Update()
        {
            roomCellText.text = $"R: {MouseInput.GetCell(roomGrid, Mouse.current.position.value).ToString()}";
            furnitureCellText.text = $"F: {MouseInput.GetCell(subGrid, Mouse.current.position.value).ToString()}";
        }
    }
}
