using UnityEngine;
using UnityEngine.UI;

public class BuffIconUI : MonoBehaviour
{
    [SerializeField] private Image image;

    public void Init(Sprite icon)
    {
        image.sprite = icon;
    }
}