using Bee.Species;
using UnityEngine;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TrailerSwarmBee : MonoBehaviour
    {
        private const float OffscreenDespawnMargin = 1.25f;

        private TrailerBeeSwarmTransition _owner;
        private SpriteRenderer _headRenderer;
        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _stingerRenderer;
        private float _baseScale = 1f;
        private float _speed;
        private float _approximateArea;

        public float ApproximateArea => _approximateArea;

        public void Initialize(
            TrailerBeeSwarmTransition owner,
            BeeSpeciesDefinitionScrObj headDefinition,
            BeeSpeciesDefinitionScrObj bodyDefinition,
            BeeSpeciesDefinitionScrObj stingerDefinition,
            Vector3 position,
            float scale,
            float speed,
            int sortingOrder)
        {
            _owner = owner;
            _speed = speed;
            _baseScale = scale;

            transform.position = position;
            ApplyVisualScale();

            EnsureRenderers();
            ApplySprites(headDefinition, bodyDefinition, stingerDefinition);
            ApplySorting(sortingOrder);
            RecalculateApproximateArea();
        }

        private void Update()
        {
            ApplyVisualScale();
            transform.position += Vector3.left * (_speed * Time.unscaledDeltaTime);

            Camera activeCamera = _owner != null ? _owner.GetTransitionCamera() : Camera.main;
            if (activeCamera == null)
                return;

            float halfWidth = activeCamera.orthographicSize * activeCamera.aspect;
            float minX = activeCamera.transform.position.x - halfWidth - GetHalfWidth() - OffscreenDespawnMargin;
            if (transform.position.x <= minX)
                Despawn();
        }

        private void ApplyVisualScale()
        {
            float multiplier = _owner != null ? _owner.GetVisualScaleMultiplier() : 1f;
            float scaledValue = _baseScale * multiplier;
            transform.localScale = new Vector3(scaledValue, scaledValue, 1f);
        }

        private void EnsureRenderers()
        {
            if (_stingerRenderer == null)
                _stingerRenderer = CreateRendererChild("Stinger");

            if (_bodyRenderer == null)
                _bodyRenderer = CreateRendererChild("Body");

            if (_headRenderer == null)
                _headRenderer = CreateRendererChild("Head");
        }

        private SpriteRenderer CreateRendererChild(string childName)
        {
            Transform child = transform.Find(childName);
            GameObject childObject = child != null ? child.gameObject : new GameObject(childName);
            childObject.transform.SetParent(transform, false);
            childObject.transform.localPosition = Vector3.zero;
            childObject.transform.localRotation = Quaternion.identity;
            childObject.transform.localScale = Vector3.one;
            childObject.layer = gameObject.layer;

            SpriteRenderer renderer = childObject.GetComponent<SpriteRenderer>();
            if (renderer == null)
                renderer = childObject.AddComponent<SpriteRenderer>();

            return renderer;
        }

        private void ApplySprites(
            BeeSpeciesDefinitionScrObj headDefinition,
            BeeSpeciesDefinitionScrObj bodyDefinition,
            BeeSpeciesDefinitionScrObj stingerDefinition)
        {
            if (_headRenderer != null)
                _headRenderer.sprite = headDefinition != null ? headDefinition.headSprite : null;

            if (_bodyRenderer != null)
                _bodyRenderer.sprite = bodyDefinition != null ? bodyDefinition.bodySprite : null;

            if (_stingerRenderer != null)
                _stingerRenderer.sprite = stingerDefinition != null ? stingerDefinition.stingerSprite : null;
        }

        private void ApplySorting(int baseSortingOrder)
        {
            if (_stingerRenderer != null)
                _stingerRenderer.sortingOrder = baseSortingOrder;

            if (_bodyRenderer != null)
                _bodyRenderer.sortingOrder = baseSortingOrder + 1;

            if (_headRenderer != null)
                _headRenderer.sortingOrder = baseSortingOrder + 2;
        }

        private void RecalculateApproximateArea()
        {
            Bounds? combined = null;
            AppendBounds(_stingerRenderer, ref combined);
            AppendBounds(_bodyRenderer, ref combined);
            AppendBounds(_headRenderer, ref combined);

            if (combined.HasValue)
            {
                Vector3 size = combined.Value.size;
                _approximateArea = Mathf.Max(0.01f, size.x * size.y);
            }
            else
            {
                _approximateArea = 0.25f;
            }
        }

        private static void AppendBounds(SpriteRenderer renderer, ref Bounds? combined)
        {
            if (renderer == null || renderer.sprite == null)
                return;

            if (combined.HasValue)
            {
                Bounds bounds = combined.Value;
                bounds.Encapsulate(renderer.bounds);
                combined = bounds;
            }
            else
            {
                combined = renderer.bounds;
            }
        }

        private float GetHalfWidth()
        {
            Bounds? combined = null;
            AppendBounds(_stingerRenderer, ref combined);
            AppendBounds(_bodyRenderer, ref combined);
            AppendBounds(_headRenderer, ref combined);
            return combined.HasValue ? combined.Value.extents.x : 0.5f;
        }

        private void Despawn()
        {
            if (_owner != null)
                _owner.NotifyBeeDespawned(this);

            Destroy(gameObject);
        }
    }
}
