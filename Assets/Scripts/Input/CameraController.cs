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

        [Header("Zoom settings")] 
        [SerializeField] private float zoomSpeed;
        [SerializeField] private float minCameraFOV;
        [SerializeField] private float maxCameraFOV;
        
        private PlayerInputActions.CameraActions _cameraActions;

        private bool _inFreeRoam;

        private Transform _spawnedBackground;

        private bool _ctrlPressed;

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
        }

        private void Update()
        {
            if (!_inFreeRoam) return;

            if (_ctrlPressed)
            {
                float zoomValue = _cameraActions.Zoom.ReadValue<float>();
            
                if (zoomValue > 0.1f && freeRoamCinemachine.Lens.OrthographicSize > minCameraFOV)
                {
                    freeRoamCinemachine.Lens.OrthographicSize -= zoomValue * (zoomSpeed * Time.deltaTime);
                }
                else if (zoomValue < -0.1f && freeRoamCinemachine.Lens.OrthographicSize < maxCameraFOV)
                {
                    freeRoamCinemachine.Lens.OrthographicSize -= zoomValue * (zoomSpeed * Time.deltaTime);
                }
            }

            var moveDir = _cameraActions.Movement.ReadValue<Vector2>();

            freeRoamTarget.Translate(moveDir * (moveSpeed * Time.deltaTime));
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