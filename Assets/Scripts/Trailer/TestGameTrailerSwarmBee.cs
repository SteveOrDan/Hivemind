using Bee.Species;
using UnityEngine;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TestGameTrailerSwarmBee : MonoBehaviour
    {
        private const float OffscreenDespawnMargin = 1.25f;

        private Camera _targetCamera;
        private TestGameTrailerSwarmOverlay _owner;
        private SpriteRenderer _headRenderer;
        private SpriteRenderer _bodyRenderer;
        private SpriteRenderer _stingerRenderer;
        private float _speed;

        public void Initialize(
            TestGameTrailerSwarmOverlay owner,
            Camera targetCamera,
            BeeSpeciesDefinitionScrObj headDefinition,
            BeeSpeciesDefinitionScrObj bodyDefinition,
            BeeSpeciesDefinitionScrObj stingerDefinition,
            Vector3 position,
            float scale,
            float speed,
            int sortingOrder)
        {
            _owner = owner;
            _targetCamera = targetCamera;
            _speed = speed;

            transform.position = position;
            transform.localScale = new Vector3(scale, scale, 1f);

            EnsureRenderers();
            ApplySprites(headDefinition, bodyDefinition, stingerDefinition);
            ApplySorting(sortingOrder);
        }

        private void Update()
        {
            transform.position += Vector3.left * (_speed * Time.unscaledDeltaTime);

            if (_targetCamera == null)
                return;

            float halfWidth = _targetCamera.orthographicSize * _targetCamera.aspect;
            float minX = _targetCamera.transform.position.x - halfWidth - GetHalfWidth() - OffscreenDespawnMargin;
            if (transform.position.x <= minX)
            {
                _owner?.NotifyBeeExited(this);
                Destroy(gameObject);
            }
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

        private float GetHalfWidth()
        {
            Bounds? combined = null;
            AppendBounds(_stingerRenderer, ref combined);
            AppendBounds(_bodyRenderer, ref combined);
            AppendBounds(_headRenderer, ref combined);
            return combined.HasValue ? combined.Value.extents.x : 0.5f;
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
    }
}
