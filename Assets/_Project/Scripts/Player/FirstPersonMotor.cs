using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonMotor : MonoBehaviour, IKnockbackReceiver
    {
        [SerializeField] private Transform cameraPivot;

        private CharacterController _controller;
        private IInputReader _inputReader;
        private IGameLoopService _gameLoopService;
        private PlayerMovementConfig _config;
        private SignalBus _signalBus;

        private float _yaw;
        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _externalVelocity;
        private Vector3 _lastFrameVelocity;
        private bool _jumpQueued;
        private float _lastSlamTime = -10f;

        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public Vector3 ExternalVelocity => _externalVelocity;
        public float VerticalVelocity => _verticalVelocity;
        public Transform CameraPivot => cameraPivot;

        [Inject]
        public void Construct(
            IInputReader inputReader,
            IGameLoopService gameLoopService,
            PlayerMovementConfig config,
            SignalBus signalBus)
        {
            _inputReader = inputReader;
            _gameLoopService = gameLoopService;
            _config = config;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _yaw = transform.eulerAngles.y;
            if (cameraPivot != null)
            {
                float xAngle = cameraPivot.localEulerAngles.x;
                _pitch = xAngle > 180f ? xAngle - 360f : xAngle;
            }
        }

        private void Start()
        {
            if (_inputReader != null)
            {
                _inputReader.OnJumpPressed += HandleJumpPressed;
            }
        }

        private void OnDestroy()
        {
            if (_inputReader != null)
            {
                _inputReader.OnJumpPressed -= HandleJumpPressed;
            }
        }

        private void Update()
        {
            if (_inputReader == null || _config == null)
            {
                return;
            }

            if (_gameLoopService != null && !_gameLoopService.IsCursorLocked)
            {
                return;
            }

            Vector2 look = _inputReader.LookInput;
            if (!float.IsFinite(look.x) || !float.IsFinite(look.y))
            {
                return;
            }

            _yaw += look.x * _config.lookSensitivity;
            _pitch = Mathf.Clamp(_pitch - look.y * _config.lookSensitivity, -85f, 85f);

            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void FixedUpdate()
        {
            if (_controller == null || _inputReader == null || _config == null)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector2 moveInput = _inputReader.MoveInput;
            if (!float.IsFinite(moveInput.x) || !float.IsFinite(moveInput.y))
            {
                moveInput = Vector2.zero;
            }

            Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            float targetSpeed = _inputReader.IsSprintHeld ? _config.sprintSpeed : _config.walkSpeed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            if (_jumpQueued && _controller.isGrounded)
            {
                _verticalVelocity = Mathf.Sqrt(Mathf.Max(0.1f, _config.jumpHeight * -2f * _config.gravity));
            }
            _jumpQueued = false;

            _verticalVelocity += _config.gravity * dt;

            if (!IsFiniteVector(_externalVelocity))
            {
                _externalVelocity = Vector3.zero;
            }

            float drag = _controller.isGrounded ? _config.groundDrag : _config.airDrag;
            float decay = Mathf.Exp(-Mathf.Max(0f, drag) * dt);
            _externalVelocity *= decay;
            if (_externalVelocity.sqrMagnitude < 0.0001f)
            {
                _externalVelocity = Vector3.zero;
            }

            Vector3 totalVelocity = moveDir * targetSpeed + Vector3.up * _verticalVelocity + _externalVelocity;
            if (!IsFiniteVector(totalVelocity))
            {
                totalVelocity = Vector3.zero;
            }

            _lastFrameVelocity = totalVelocity;
            _controller.Move(totalVelocity * dt);

            if ((_controller.collisionFlags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        public void ApplyImpulse(Vector3 impulse, Vector3 worldHitPoint, GameObject source = null)
        {
            if (!IsFiniteVector(impulse))
            {
                return;
            }

            if (impulse.y > 1.5f && _verticalVelocity < 0f)
            {
                _verticalVelocity = 0f;
            }

            _externalVelocity += impulse;
            _externalVelocity = Vector3.ClampMagnitude(_externalVelocity, 24f);
        }

        public void ClampUpwardExternalVelocity(float maxUpwardSpeed)
        {
            if (_externalVelocity.y > maxUpwardSpeed)
            {
                _externalVelocity.y = maxUpwardSpeed;
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (_config == null)
            {
                return;
            }

            float impactSpeed = -Vector3.Dot(_lastFrameVelocity, hit.normal);
            if (impactSpeed > _config.slamSpeedThreshold && Time.time - _lastSlamTime > 0.25f)
            {
                _lastSlamTime = Time.time;
                _signalBus?.Fire(new PlayerSlamSignal(impactSpeed, hit.point));

                float normalExt = Vector3.Dot(_externalVelocity, hit.normal);
                if (normalExt < 0f)
                {
                    _externalVelocity -= hit.normal * (normalExt * 1.35f);
                }
            }

            Rigidbody body = hit.collider.attachedRigidbody;
            if (body != null && !body.isKinematic)
            {
                Vector3 pushDir = new Vector3(hit.moveDirection.x, 0.1f, hit.moveDirection.z);
                if (pushDir.sqrMagnitude > 0.001f)
                {
                    float pushStrength = Mathf.Max(2f, _lastFrameVelocity.magnitude) * _config.playerMassPushFactor;
                    body.AddForceAtPosition(pushDir.normalized * pushStrength, hit.point, ForceMode.Impulse);
                }
            }
        }

        private void HandleJumpPressed()
        {
            _jumpQueued = true;
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        }
    }
}
