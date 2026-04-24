using UnityEngine;

namespace EditSystem.WorkbenchEditMode
{
    public class WorkbenchPrefab : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;

        public void UpdateRendering(Vector3 position, int rotation, bool mirrored, Sprite sprite)
        {
            gameObject.SetActive(true);
            transform.position = position;
            gameObject.transform.rotation = Quaternion.Euler(0f, 0f, -rotation * 60f);
            gameObject.transform.localScale = new Vector3(mirrored ? -1f : 1f, 1f, 1f);
            spriteRenderer.sprite = sprite;
        }

        public void UpdateColor(Color color)
        {
            spriteRenderer.color = color;
        }
    }
}