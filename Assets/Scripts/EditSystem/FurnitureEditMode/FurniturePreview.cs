using UnityEngine;

namespace EditSystem.FurnitureEditMode
{
    public class FurniturePreview : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Transform rangeCircle;

        public void UpdateRendering(Vector3 position, int rotation, bool mirrored, Sprite sprite, float buffRange, Color color)
        {
            gameObject.SetActive(true);
            transform.position = position;
            gameObject.transform.rotation = Quaternion.Euler(0f, 0f, -rotation * 60f);
            gameObject.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            spriteRenderer.sprite = sprite;
            spriteRenderer.color = color;
            rangeCircle.localScale = new Vector3(buffRange * 8f, buffRange * 8f, 1f); // * 2 (radius to diameter) * 4 (grid scale balancing)
        }
    }
}