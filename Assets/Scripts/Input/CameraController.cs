using Unity.Cinemachine;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Input
{
    public class CameraController : MonoBehaviour
    {
        private const float BackgroundWorldZ = 2f;
        public static CameraController Instance;

        [Header("Free Roam Camera Settings")] 
        [SerializeField] private CinemachineCamera freeRoamCinemachine;
        [Space]
        [SerializeField] private float moveSpeed;
        [SerializeField] private Transform freeRoamTarget;
        [SerializeField] private GameObject backgroundPrefab;
        [Space]
        [SerializeField] private float toFreeRoamTime;
        [SerializeField] private AnimationCurve blendToFreeRoamCurve;

        [Header("Follow Target Camera Settings")] 
        [SerializeField] private CinemachineCamera followTargetCinemachine;
        [Space]
        [SerializeField] private float toFollowTargetTime;
        [SerializeField] private AnimationCurve blendToFollowCurve;

        // AFTER
        [Header("Zoom settings")]
        [Tooltip("Orthographic-size change per scroll notch. Higher = faster zoom.")]
        [SerializeField] private float zoomStep = 1.2f;
        [Tooltip("How snappily the zoom eases to its target. Higher = snappier, lower = smoother.")]
        [SerializeField] private float zoomSmoothing = 14f;
        [SerializeField] private float minCameraFOV;
        [SerializeField] private float maxCameraFOV;
        
        private PlayerInputActions.CameraActions _cameraActions;

        private bool _inFreeRoam;

        private Transform _spawnedBackground;

        private bool _ctrlPressed;
        
        private float _targetOrthoSize;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            EnsureBackgroundInstance();
            SetCameraFreeRoaming();
        }

        private void Start()
        {
            _cameraActions = InputManager.Instance.Camera;

            CinemachineCore.GetBlendOverride = BlendOverrideHandler;
            
            _ctrlPressed = false;
            
            _cameraActions.Ctrl.started += _ => _ctrlPressed = true;
            _cameraActions.Ctrl.canceled += _ => _ctrlPressed = false;
            
            // Camera runs on real time: keeps moving while the sim is paused and
            // doesn't speed up at 2x/3x. (Cinemachine damps the follow on its own
            // clock, so this is what actually un-freezes the view during pause.)
            var brain = FindFirstObjectByType<CinemachineBrain>();
            if (brain != null) brain.IgnoreTimeScale = true;
        }

        private void Update()
        {
            if (!_inFreeRoam) return;

            HandleZoom();
            HandleMovement();
        }

        private void HandleZoom()
        {
            // Lazily seed the target so it matches the current zoom on first use.
            if (_targetOrthoSize <= 0f)
                _targetOrthoSize = freeRoamCinemachine.Lens.OrthographicSize;

            if (_ctrlPressed)
            {
                var zoomValue = _cameraActions.Zoom.ReadValue<float>();
                if (Mathf.Abs(zoomValue) > 0.1f)
                    _targetOrthoSize = Mathf.Clamp(
                        _targetOrthoSize - Mathf.Sign(zoomValue) * zoomStep,
                        minCameraFOV, maxCameraFOV);
            }

            // Frame-rate-independent ease toward the target. Unscaled time -> smooth
            // while paused and identical speed at 1x / 2x / 3x.
            var size = freeRoamCinemachine.Lens.OrthographicSize;
            freeRoamCinemachine.Lens.OrthographicSize = Mathf.Lerp(
                size, _targetOrthoSize, 1f - Mathf.Exp(-zoomSmoothing * Time.unscaledDeltaTime));
        }

        private void HandleMovement()
        {
            var moveDir = _cameraActions.Movement.ReadValue<Vector2>();
            freeRoamTarget.Translate(moveDir * (moveSpeed * Time.unscaledDeltaTime));
            SyncBackgroundToFreeRoamTarget();
        } 

        private CinemachineBlendDefinition BlendOverrideHandler(
            ICinemachineCamera fromVcam, ICinemachineCamera toVcam,
            CinemachineBlendDefinition defaultBlend,
            Object owner)
        {
            if (_inFreeRoam)
                return new CinemachineBlendDefinition
                {
                    Time = toFreeRoamTime,
                    Style = CinemachineBlendDefinition.Styles.Custom,
                    CustomCurve = blendToFreeRoamCurve
                };

            return new CinemachineBlendDefinition
            {
                Time = toFollowTargetTime,
                Style = CinemachineBlendDefinition.Styles.Custom,
                CustomCurve = blendToFollowCurve
            };
        }

        public void SetCameraFollowTarget(Transform target)
        {
            _inFreeRoam = false;

            freeRoamCinemachine.Priority = 0;
            followTargetCinemachine.Priority = 10;

            followTargetCinemachine.Target = new CameraTarget
            {
                TrackingTarget = target,
                LookAtTarget = target
            };
        }

        public void SetCameraFreeRoaming()
        {
            _inFreeRoam = true;

            if (followTargetCinemachine.Target.TrackingTarget != null)
            {
                freeRoamTarget.position = followTargetCinemachine.Target.TrackingTarget.position;
            }
            
            followTargetCinemachine.Target = new CameraTarget
            {
                TrackingTarget = null,
                LookAtTarget = null
            };
            SyncBackgroundToFreeRoamTarget();

            followTargetCinemachine.Priority = 0;
            freeRoamCinemachine.Priority = 10;
        }

        private void EnsureBackgroundInstance()
        {
            if (backgroundPrefab == null || freeRoamTarget == null || _spawnedBackground != null)
                return;

            var backgroundInstance = Instantiate(backgroundPrefab, freeRoamTarget);
            _spawnedBackground = backgroundInstance.transform;
            _spawnedBackground.localScale = backgroundPrefab.transform.localScale;
            SyncBackgroundToFreeRoamTarget();
        }

        private void SyncBackgroundToFreeRoamTarget()
        {
            if (_spawnedBackground == null || Camera.main == null)
                return;

            var cameraPosition = Camera.main.transform.position;
            _spawnedBackground.position = new Vector3(cameraPosition.x, cameraPosition.y, BackgroundWorldZ);
        }
    }
}