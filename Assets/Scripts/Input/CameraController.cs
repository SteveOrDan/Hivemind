using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace Input
{
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance;
        
        private PlayerInputActions.CameraActions _cameraActions;

        [Header("Free Roam Camera Settings")]
        [SerializeField] private CinemachineCamera freeRoamCinemachine;
        [Space]
        [SerializeField] private float moveSpeed;
        [SerializeField] private Transform freeRoamTarget;
        [Space]
        [SerializeField] private float toFreeRoamTime;
        [SerializeField] private AnimationCurve blendToFreeRoamCurve;
        
        [Header("Follow Target Camera Settings")]
        [SerializeField] private CinemachineCamera followTargetCinemachine;
        [Space]
        [SerializeField] private float toFollowTargetTime;
        [SerializeField] private AnimationCurve blendToFollowCurve;
        
        private bool _inFreeRoam;
        
        [Header("Testing")]
        [SerializeField] private Transform testFollowTarget;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            
            Instance = this;
            
            SetCameraFreeRoaming();
        }

        private void Start()
        {
            _cameraActions = InputManager.Instance.Camera;
            
            CinemachineCore.GetBlendOverride = BlendOverrideHandler;
        }
        
        private CinemachineBlendDefinition BlendOverrideHandler(
            ICinemachineCamera fromVcam, ICinemachineCamera toVcam,
            CinemachineBlendDefinition defaultBlend,
            Object owner)
        {
            if (_inFreeRoam)
            {
                return new CinemachineBlendDefinition
                {
                    Time = toFreeRoamTime,
                    Style = CinemachineBlendDefinition.Styles.Custom,
                    CustomCurve = blendToFreeRoamCurve
                };
            }
            
            return new CinemachineBlendDefinition
            {
                Time = toFollowTargetTime,
                Style = CinemachineBlendDefinition.Styles.Custom,
                CustomCurve = blendToFollowCurve
            };
        }

        private void Update()
        {
            // Testing - TODO: Delete
            if (Keyboard.current.lKey.wasPressedThisFrame)
            {
                if (_inFreeRoam)
                {
                    SetCameraFollowTarget(testFollowTarget);
                }
                else
                {
                    SetCameraFreeRoaming();
                }
            }
            
            if (!_inFreeRoam) return;
            
            Vector2 moveDir = _cameraActions.Movement.ReadValue<Vector2>();
            
            freeRoamTarget.Translate(moveDir * (moveSpeed * Time.deltaTime));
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
            freeRoamTarget.position = followTargetCinemachine.Target.TrackingTarget.position;
            
            followTargetCinemachine.Priority = 0;
            freeRoamCinemachine.Priority = 10;
        }
    }
}