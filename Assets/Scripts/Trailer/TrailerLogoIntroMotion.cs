using UnityEngine;

namespace Trailer
{
    [DisallowMultipleComponent]
    public class TrailerLogoIntroMotion : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private SpriteRenderer targetSpriteRenderer;
        [SerializeField] private float enterDuration = 2.2f;
        [SerializeField] private float holdDuration = 1.5f;
        [SerializeField] private float exitDuration = 1.8f;
        [SerializeField] private float offscreenMargin = 0.75f;
        [SerializeField] private bool useUnscaledTime = true;

        private Vector3 _startPosition;
        private Vector3 _centerPosition;
        private Vector3 _endPosition;
        private float _elapsed;
        private bool _isInitialized;

        private void Awake()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            if (targetSpriteRenderer == null)
                targetSpriteRenderer = GetComponent<SpriteRenderer>();

        }

        private void Start()
        {
            InitializeMotion();
        }

        public void ConfigureForRuntime(Camera runtimeCamera, SpriteRenderer runtimeSpriteRenderer = null)
        {
            if (runtimeCamera != null)
                targetCamera = runtimeCamera;

            if (runtimeSpriteRenderer != null)
                targetSpriteRenderer = runtimeSpriteRenderer;

            InitializeMotion();
        }

        private void Update()
        {
            if (!_isInitialized)
                InitializeMotion();

            float deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            _elapsed += deltaTime;

            if (_elapsed <= enterDuration)
            {
                float t = EaseOutCubic(_elapsed / Mathf.Max(enterDuration, 0.0001f));
                transform.position = Vector3.LerpUnclamped(_startPosition, _centerPosition, t);
                return;
            }

            if (_elapsed <= enterDuration + holdDuration)
            {
                transform.position = _centerPosition;
                return;
            }

            float exitElapsed = _elapsed - enterDuration - holdDuration;
            if (exitElapsed <= exitDuration)
            {
                float t = EaseInCubic(exitElapsed / Mathf.Max(exitDuration, 0.0001f));
                transform.position = Vector3.LerpUnclamped(_centerPosition, _endPosition, t);
                return;
            }

            transform.position = _endPosition;
        }

        private void InitializeMotion()
        {
            RecalculatePositions();
            _elapsed = 0f;
            transform.position = _startPosition;
            _isInitialized = true;
        }

        private void RecalculatePositions()
        {
            if (targetCamera == null)
            {
                _startPosition = transform.position;
                _centerPosition = Vector3.zero;
                _endPosition = new Vector3(0f, -10f, transform.position.z);
                return;
            }

            Vector3 cameraPosition = targetCamera.transform.position;
            float halfHeight = targetCamera.orthographicSize;
            float logoHalfHeight = GetLogoHalfHeight();
            float z = transform.position.z;

            _centerPosition = new Vector3(cameraPosition.x, cameraPosition.y, z);
            _startPosition = new Vector3(
                cameraPosition.x,
                cameraPosition.y + halfHeight + logoHalfHeight + offscreenMargin,
                z);
            _endPosition = new Vector3(
                cameraPosition.x,
                cameraPosition.y - halfHeight - logoHalfHeight - offscreenMargin,
                z);
        }

        private float GetLogoHalfHeight()
        {
            if (targetSpriteRenderer == null || targetSpriteRenderer.sprite == null)
                return 0.5f;

            return targetSpriteRenderer.bounds.extents.y;
        }

        private static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseInCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * t;
        }
    }
}
