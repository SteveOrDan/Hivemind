using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TrailerTitleSequence : MonoBehaviour
    {
        private const float PixelsPerUnit = 100f;
        private static readonly Rect[] PongSpriteRects =
        {
            new(11f, 270f, 185f, 230f),
            new(185f, 282f, 64f, 61f),
            new(209f, 342f, 159f, 158f),
            new(381f, 342f, 158f, 158f),
            new(552f, 342f, 158f, 158f),
            new(248f, 282f, 18f, 34f),
            new(279f, 282f, 238f, 48f),
            new(530f, 282f, 40f, 42f),
            new(583f, 282f, 174f, 47f),
        };

        [Header("Sprites")]
        [SerializeField] private Sprite mainLogoSprite;
        [SerializeField] private Sprite[] pongLogoSprites = new Sprite[9];

        [Header("Fade Timing")]
        [SerializeField] private float initialDelay = 0.2f;
        [SerializeField] private float mainLogoFadeDuration = 1.2f;
        [SerializeField] private float delayBeforePongLogo = 0.5f;
        [SerializeField] private float pongLogoFadeDuration = 0.9f;

        [Header("Layout")]
        [SerializeField] private float mainLogoScale = 1f;
        [SerializeField] private float pongLogoScale = 0.85f;
        [SerializeField] private Vector2 pongScreenMargin = new(0.55f, 0.45f);
        [SerializeField] private int mainLogoSortingOrder = 200;
        [SerializeField] private int pongLogoSortingOrder = 210;

        private Camera _targetCamera;
        private Image _mainLogoImage;
        private Image[] _pongImages;

        private void Start()
        {
            _targetCamera = Camera.main;
            if (_targetCamera == null || mainLogoSprite == null || pongLogoSprites == null || pongLogoSprites.Length < 9)
                return;

            CreateMainLogo();
            CreatePongLogo();
            StartCoroutine(PlaySequence());
        }

        private void CreateMainLogo()
        {
            Canvas canvas = CreateCanvas();
            GameObject logoObject = new("TrailerMainLogo");
            logoObject.transform.SetParent(canvas.transform, false);

            RectTransform rect = logoObject.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = mainLogoSprite.rect.size * mainLogoScale;

            _mainLogoImage = logoObject.AddComponent<Image>();
            _mainLogoImage.sprite = mainLogoSprite;
            _mainLogoImage.preserveAspect = true;
            _mainLogoImage.color = new Color(1f, 1f, 1f, 0f);
        }

        private void CreatePongLogo()
        {
            Canvas canvas = GetComponentInChildren<Canvas>();
            if (canvas == null)
                canvas = CreateCanvas();

            GameObject pongRoot = new("TrailerPongLogo");
            pongRoot.transform.SetParent(canvas.transform, false);

            float minX = PongSpriteRects[0].x;
            float minY = PongSpriteRects[0].y;
            float maxX = PongSpriteRects[0].xMax;
            float maxY = PongSpriteRects[0].yMax;

            for (int i = 1; i < PongSpriteRects.Length; i++)
            {
                minX = Mathf.Min(minX, PongSpriteRects[i].xMin);
                minY = Mathf.Min(minY, PongSpriteRects[i].yMin);
                maxX = Mathf.Max(maxX, PongSpriteRects[i].xMax);
                maxY = Mathf.Max(maxY, PongSpriteRects[i].yMax);
            }

            RectTransform rootRect = pongRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(1f, 0f);
            rootRect.anchorMax = new Vector2(1f, 0f);
            rootRect.pivot = new Vector2(1f, 0f);
            rootRect.anchoredPosition = new Vector2(-pongScreenMargin.x * 100f, pongScreenMargin.y * 100f);
            rootRect.sizeDelta = new Vector2((maxX - minX) * pongLogoScale, (maxY - minY) * pongLogoScale);

            _pongImages = new Image[pongLogoSprites.Length];
            for (int i = 0; i < pongLogoSprites.Length; i++)
            {
                GameObject partObject = new($"PongLogoPart_{i}");
                partObject.transform.SetParent(pongRoot.transform, false);

                RectTransform rect = partObject.AddComponent<RectTransform>();
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = Vector2.zero;
                rect.anchoredPosition = new Vector2(
                    (PongSpriteRects[i].x - minX) * pongLogoScale,
                    (PongSpriteRects[i].y - minY) * pongLogoScale);
                rect.sizeDelta = new Vector2(PongSpriteRects[i].width * pongLogoScale, PongSpriteRects[i].height * pongLogoScale);

                Image image = partObject.AddComponent<Image>();
                image.sprite = pongLogoSprites[i];
                image.preserveAspect = true;
                image.color = new Color(1f, 1f, 1f, 0f);
                _pongImages[i] = image;
            }
        }

        private Canvas CreateCanvas()
        {
            Canvas existingCanvas = GetComponentInChildren<Canvas>();
            if (existingCanvas != null)
                return existingCanvas;

            GameObject canvasObject = new("TrailerTitleCanvas");
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = Mathf.Max(mainLogoSortingOrder, pongLogoSortingOrder);

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private IEnumerator PlaySequence()
        {
            yield return new WaitForSecondsRealtime(initialDelay);
            yield return FadeImage(_mainLogoImage, mainLogoFadeDuration);
            yield return new WaitForSecondsRealtime(delayBeforePongLogo);
            yield return FadeImages(_pongImages, pongLogoFadeDuration);
        }

        private static IEnumerator FadeImage(Image image, float duration)
        {
            if (image == null)
                yield break;

            float elapsed = 0f;
            duration = Mathf.Max(0.01f, duration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float alpha = Mathf.Clamp01(elapsed / duration);
                Color color = image.color;
                color.a = alpha;
                image.color = color;
                yield return null;
            }

            Color finalColor = image.color;
            finalColor.a = 1f;
            image.color = finalColor;
        }

        private static IEnumerator FadeImages(Image[] images, float duration)
        {
            if (images == null || images.Length == 0)
                yield break;

            float elapsed = 0f;
            duration = Mathf.Max(0.01f, duration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float alpha = Mathf.Clamp01(elapsed / duration);
                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i] == null)
                        continue;

                    Color color = images[i].color;
                    color.a = alpha;
                    images[i].color = color;
                }

                yield return null;
            }

            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == null)
                    continue;

                Color color = images[i].color;
                color.a = 1f;
                images[i].color = color;
            }
        }
    }
}
