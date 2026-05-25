using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TrailerLogoBeeFlapAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetSpriteRenderer;
        [SerializeField] private Image targetImage;
        [SerializeField] private List<Sprite> frames = new();
        [SerializeField] private string resourcesFolder = "TrailerLogoWithBees";
        [SerializeField] private string framePrefix = "LogoWithBees_flap_";
        [SerializeField] private int expectedFrameCount = 4;
        [SerializeField] private float framesPerSecond = 8f;
        [SerializeField] private bool useUnscaledTime = true;

        private float _timer;
        private int _frameIndex;
        private int _direction = 1;

        private void Awake()
        {
            if (targetSpriteRenderer == null)
                targetSpriteRenderer = GetComponent<SpriteRenderer>();

            if (targetImage == null)
                targetImage = GetComponent<Image>();

            if (frames == null || frames.Count == 0)
                LoadFramesFromResources();

            ApplyFrame(0);
        }

        public void ConfigureForRuntime(
            SpriteRenderer runtimeSpriteRenderer,
            string runtimeResourcesFolder,
            string runtimeFramePrefix,
            int runtimeExpectedFrameCount,
            float runtimeFramesPerSecond)
        {
            targetSpriteRenderer = runtimeSpriteRenderer;
            resourcesFolder = runtimeResourcesFolder;
            framePrefix = runtimeFramePrefix;
            expectedFrameCount = runtimeExpectedFrameCount;
            framesPerSecond = runtimeFramesPerSecond;

            frames.Clear();
            _timer = 0f;
            _frameIndex = 0;
            _direction = 1;

            LoadFramesFromResources();
            ApplyFrame(0);
        }

        private void Update()
        {
            if (frames.Count <= 1 || framesPerSecond <= 0f)
                return;

            float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            _timer += deltaTime * framesPerSecond;

            if (_timer < 1f)
                return;

            int stepCount = Mathf.FloorToInt(_timer);
            _timer -= stepCount;

            for (int i = 0; i < stepCount; i++)
                AdvanceFrame();
        }

        private void AdvanceFrame()
        {
            if (frames.Count <= 1)
                return;

            if (_frameIndex >= frames.Count - 1)
                _direction = -1;
            else if (_frameIndex <= 0)
                _direction = 1;

            _frameIndex += _direction;
            _frameIndex = Mathf.Clamp(_frameIndex, 0, frames.Count - 1);
            ApplyFrame(_frameIndex);
        }

        private void LoadFramesFromResources()
        {
            frames.Clear();

            for (int i = 1; i <= expectedFrameCount; i++)
            {
                Sprite frame = Resources.Load<Sprite>($"{resourcesFolder}/{framePrefix}{i}");
                if (frame != null)
                    frames.Add(frame);
            }
        }

        private void ApplyFrame(int frameIndex)
        {
            if (frames.Count == 0)
                return;

            Sprite frame = frames[Mathf.Clamp(frameIndex, 0, frames.Count - 1)];

            if (targetSpriteRenderer != null)
                targetSpriteRenderer.sprite = frame;

            if (targetImage != null)
                targetImage.sprite = frame;
        }
    }
}
