using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace EditSystem
{
    /// <summary>
    /// A mode button that can switch between Off (unselected) and On (selected) states.
    /// On state: shows onSprite, extends to selectedWidth. Off state: offSprite, normalWidth.
    /// Animates the width change for a smooth transition.
    /// </summary>
    [RequireComponent(typeof(Image), typeof(RectTransform))]
    public class ModeButton : MonoBehaviour
    {
        [Header("Sprites")]
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;

        [Header("Widths")]
        [SerializeField] private float offWidth = 150f;
        [SerializeField] private float onWidth  = 200f;

        [Header("Animation")]
        [SerializeField] private float animationDuration = 0.15f;

        private Image          _image;
        private RectTransform  _rect;
        private Coroutine      _coroutine;
        private bool           _isOn;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _rect  = GetComponent<RectTransform>();

            // Initialize to off state without animation
            _image.sprite = offSprite;
            _rect.sizeDelta = new Vector2(offWidth, _rect.sizeDelta.y);
            _isOn = false;
        }

        public void SetSelected(bool selected)
        {
            if (_isOn == selected) return;
            _isOn = selected;

            _image.sprite = selected ? onSprite : offSprite;

            float targetWidth = selected ? onWidth : offWidth;
            if (_coroutine != null) StopCoroutine(_coroutine);
            _coroutine = StartCoroutine(AnimateWidth(targetWidth));
        }

        private IEnumerator AnimateWidth(float targetWidth)
        {
            float startWidth = _rect.sizeDelta.x;
            float elapsed   = 0f;

            while (elapsed < animationDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / animationDuration));
                _rect.sizeDelta = new Vector2(
                    Mathf.Lerp(startWidth, targetWidth, t),
                    _rect.sizeDelta.y);
                yield return null;
            }

            _rect.sizeDelta = new Vector2(targetWidth, _rect.sizeDelta.y);
        }
    }
}