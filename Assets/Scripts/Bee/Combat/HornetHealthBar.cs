using UnityEngine;

namespace Bee.Combat
{
    /// <summary>
    ///     A simple world-space health bar above the hornet: a red "fill" rectangle
    ///     that drains as the hornet takes damage, on a dark background.
    ///     Self-contained — builds its own quads from a 1x1 white texture, so you
    ///     don't need to create any sprites or child objects.
    ///     Reads the replicated DamageFraction, so it updates on every client.
    /// </summary>
    public class HornetHealthBar : MonoBehaviour
    {
        [SerializeField] private GiantHornet hornet;

        [Header("Layout")]
        [SerializeField] private float width = 1.5f;
        [SerializeField] private float height = 0.18f;
        [SerializeField] private float yOffset = 0.7f;

        [Header("Colors")]
        [SerializeField] private Color fillColor = Color.red;
        [SerializeField] private Color backgroundColor = new(0f, 0f, 0f, 0.6f);

        private Transform _fill;
        private static Sprite _squareSprite;

        private void Awake()
        {
            if (hornet == null) hornet = GetComponentInParent<GiantHornet>();
            BuildBar();
        }

        private static Sprite GetSquare()
        {
            if (_squareSprite != null) return _squareSprite;

            var tex = Texture2D.whiteTexture;
            _squareSprite = Sprite.Create(
                tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), tex.width);
            return _squareSprite;
        }

        private void BuildBar()
        {
            // Render just above the hornet's own sprite.
            var hornetRenderer = hornet != null ? hornet.GetComponentInChildren<SpriteRenderer>() : null;
            var layerId = hornetRenderer != null ? hornetRenderer.sortingLayerID : 0;
            var baseOrder = hornetRenderer != null ? hornetRenderer.sortingOrder : 0;

            var bg = MakeQuad("HealthBarBG", backgroundColor, layerId, baseOrder + 10);
            bg.localScale = new Vector3(width, height, 1f);
            bg.localPosition = new Vector3(0f, yOffset, 0f);

            var fill = MakeQuad("HealthBarFill", fillColor, layerId, baseOrder + 11);
            fill.localScale = new Vector3(width, height, 1f);
            fill.localPosition = new Vector3(0f, yOffset, 0f);
            _fill = fill;
        }

        private Transform MakeQuad(string quadName, Color color, int sortingLayerId, int sortingOrder)
        {
            var go = new GameObject(quadName);
            go.transform.SetParent(transform, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetSquare();
            sr.color = color;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = sortingOrder;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (hornet == null || _fill == null) return;

            var remaining = Mathf.Clamp01(1f - hornet.DamageFraction);
            var w = width * remaining;

            // Scale the fill and keep its LEFT edge fixed so it drains to the right.
            _fill.localScale = new Vector3(w, height, 1f);
            _fill.localPosition = new Vector3(-width * 0.5f + w * 0.5f, yOffset, 0f);
        }
    }
}