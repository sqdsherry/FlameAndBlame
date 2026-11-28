using FlameAndBlame.Core;
using FlameAndBlame.Props;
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
        private bool _wasGrounded = true;
        private float _minAirborneYSpeed;
        private ClimbableLadder _activeLadder;
        private float _ladderReenterBlockUntil;
        private float _carrySpeedMultiplier = 1f;

        public bool IsGrounded => _controller != null && _controller.isGrounded;
        public bool IsClimbing => _activeLadder != null;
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

            Vector3 pos = transform.position;
            if (!IsFiniteVector(pos) ||
                pos.y < -5f ||
                Mathf.Abs(pos.x) > 16f ||
                pos.z < -21f ||
                pos.z > 12f)
            {
                _controller.enabled = false;
                _verticalVelocity = 0f;
                _externalVelocity = Vector3.zero;
                transform.position = new Vector3(0f, 1.2f, -11.0f);
                _controller.enabled = true;
                return;
            }

            Vector2 moveInput = _inputReader.MoveInput;
            if (!float.IsFinite(moveInput.x) || !float.IsFinite(moveInput.y))
            {
                moveInput = Vector2.zero;
            }

            if (IsClimbing)
            {
                if (_inputReader.IsAttackHeld)
                {
                    Vector3 exitPush = _activeLadder != null ? _activeLadder.ExitNormal * 2.5f : -transform.forward * 2.5f;
                    _activeLadder = null;
                    _ladderReenterBlockUntil = Time.time + 0.35f;
                    _externalVelocity += exitPush;
                }
                else if (_jumpQueued)
                {
                    _jumpQueued = false;
                    Vector3 exitPush = _activeLadder != null ? _activeLadder.ExitNormal * 4.5f : -transform.forward * 4.5f;
                    _activeLadder = null;
                    _ladderReenterBlockUntil = Time.time + 0.35f;
                    _verticalVelocity = Mathf.Sqrt(Mathf.Max(0.1f, _config.jumpHeight * -2f * _config.gravity));
                    _externalVelocity = exitPush;
                }
                else
                {
                    _verticalVelocity = 0f;
                    _externalVelocity = Vector3.MoveTowards(_externalVelocity, Vector3.zero, 25f * dt);
                    Vector3 climbVel = Vector3.up * (moveInput.y * _config.climbSpeed)
                                     + transform.right * (moveInput.x * (_config.climbSpeed * 0.45f))
                                     + _externalVelocity;
                    if (!IsFiniteVector(climbVel))
                    {
                        climbVel = Vector3.zero;
                    }

                    _lastFrameVelocity = climbVel;
                    _controller.Move(climbVel * dt);
                    _minAirborneYSpeed = 0f;
                    _wasGrounded = _controller.isGrounded;

                    if (moveInput.y < -0.15f && _controller.isGrounded)
                    {
                        _activeLadder = null;
                        _ladderReenterBlockUntil = Time.time + 0.25f;
                    }
                    return;
                }
            }

            Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            if (moveDir.sqrMagnitude > 1f)
            {
                moveDir.Normalize();
            }

            float targetSpeed = (_inputReader.IsSprintHeld ? _config.sprintSpeed : _config.walkSpeed) * _carrySpeedMultiplier;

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

            bool useGroundDrag = _controller.isGrounded && _externalVelocity.y <= 1.0f;
            float drag = useGroundDrag ? _config.groundDrag : _config.airDrag;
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

            bool groundedAfterMove = _controller.isGrounded;
            if (!groundedAfterMove)
            {
                _minAirborneYSpeed = Mathf.Min(_minAirborneYSpeed, totalVelocity.y);
            }
            else
            {
                if (!_wasGrounded)
                {
                    float fallSpeed = -_minAirborneYSpeed;
                    if (fallSpeed > _config.hardLandingSpeedThreshold)
                    {
                        _signalBus?.Fire(new PlayerLandedSignal(fallSpeed, transform.position));
                    }
                }
                _minAirborneYSpeed = 0f;
            }
            _wasGrounded = groundedAfterMove;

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

            if (IsClimbing)
            {
                _activeLadder = null;
                _ladderReenterBlockUntil = Time.time + 0.35f;
            }

            if (impulse.y > 1.5f && _verticalVelocity < 0f)
            {
                _verticalVelocity = 0f;
            }
            else if (!IsGrounded && impulse.y > 0.05f && _verticalVelocity < 0f)
            {
                _verticalVelocity = Mathf.MoveTowards(_verticalVelocity, 0f, impulse.y * 2.5f);
            }

            _externalVelocity += impulse;
            _externalVelocity = Vector3.ClampMagnitude(_externalVelocity, 24f);
        }

        public void LaunchExternal(Vector3 launchVelocity)
        {
            if (!IsFiniteVector(launchVelocity))
            {
                return;
            }

            if (IsClimbing)
            {
                _activeLadder = null;
                _ladderReenterBlockUntil = Time.time + 0.25f;
            }

            _verticalVelocity = 0f;
            _jumpQueued = false;
            _minAirborneYSpeed = 0f;
            _externalVelocity = launchVelocity;
        }

        public void EnterLadder(ClimbableLadder ladder)
        {
            if (ladder == null || Time.time < _ladderReenterBlockUntil)
            {
                return;
            }

            _activeLadder = ladder;
            _verticalVelocity = 0f;
            _externalVelocity = Vector3.zero;
            _jumpQueued = false;
            _minAirborneYSpeed = 0f;
        }

        public void ExitLadder(ClimbableLadder ladder)
        {
            if (_activeLadder == ladder || ladder == null)
            {
                _activeLadder = null;
            }
        }

        public void ClampUpwardExternalVelocity(float maxUpwardSpeed)
        {
            if (_externalVelocity.y > maxUpwardSpeed)
            {
                _externalVelocity.y = maxUpwardSpeed;
            }
        }

        public void SetCarrySpeedMultiplier(float multiplier)
        {
            _carrySpeedMultiplier = Mathf.Clamp(multiplier, 0.25f, 1.25f);
        }

        public void SetLookDirection(Vector3 worldForward)
        {
            if (!IsFiniteVector(worldForward) || worldForward.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 dir = worldForward.normalized;
            _yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            _pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg, -85f, 85f);

            transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (cameraPivot != null)
            {
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (_config == null)
            {
                return;
            }

            float impactSpeed = -Vector3.Dot(_lastFrameVelocity, hit.normal);
            if (impactSpeed > 5.5f)
            {
                BreakableFloorSection floorSection = hit.collider.GetComponentInParent<BreakableFloorSection>();
                if (floorSection != null)
                {
                    floorSection.ApplyImpactDamage(impactSpeed);
                }
            }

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
