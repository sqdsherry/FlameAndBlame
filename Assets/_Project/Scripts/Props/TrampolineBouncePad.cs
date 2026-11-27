using FlameAndBlame.Core;
using FlameAndBlame.Player;
using FlameAndBlame.Rescue;
using FlameAndBlame.Teammate;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Props
{
    public class TrampolineBouncePad : MonoBehaviour, IWaterInteractable, ITriggerRelayTarget
    {
        private struct BounceCooldownEntry
        {
            public int InstanceId;
            public float ReadyTime;
        }

        private const int CooldownCapacity = 16;

        [SerializeField] private Transform padVisual;
        [SerializeField] private BoxCollider bounceTrigger;
        [SerializeField] private float bounceCooldown = 0.25f;
        [SerializeField] private float playerGroundedBounceSpeed = 16.5f;
        [SerializeField] private float playerBoostedBounceSpeed = 18.0f;
        [SerializeField] private float teammateBounceSpeed = 15.0f;
        [SerializeField] private float propBounceSpeed = 12.5f;

        private readonly BounceCooldownEntry[] _cooldowns = new BounceCooldownEntry[CooldownCapacity];
        private readonly Collider[] _waterOverlapBuffer = new Collider[12];

        private SignalBus _signalBus;
        private IInputReader _inputReader;
        private Vector3 _baseVisualScale = Vector3.one;
        private float _squashAmount;
        private float _lastWaterNudgeTime = -10f;

        [Inject]
        public void Construct(SignalBus signalBus, [InjectOptional] IInputReader inputReader)
        {
            _signalBus = signalBus;
            _inputReader = inputReader;
        }

        private void Awake()
        {
            if (padVisual != null)
            {
                _baseVisualScale = padVisual.localScale;
            }
        }

        private void Update()
        {
            if (padVisual == null || _squashAmount <= 0.0001f)
            {
                return;
            }

            _squashAmount = Mathf.MoveTowards(_squashAmount, 0f, Time.deltaTime * 2.8f);
            float yFactor = 1f - _squashAmount;
            float xzFactor = 1f + _squashAmount * 0.45f;
            padVisual.localScale = new Vector3(
                _baseVisualScale.x * xzFactor,
                _baseVisualScale.y * yFactor,
                _baseVisualScale.z * xzFactor);
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            TriggerVisualSquash(0.22f);

            if (bounceTrigger == null || Time.time - _lastWaterNudgeTime < 0.25f)
            {
                return;
            }

            _lastWaterNudgeTime = Time.time;
            Bounds bounds = bounceTrigger.bounds;
            int count = Physics.OverlapBoxNonAlloc(
                bounds.center + Vector3.up * 0.25f,
                bounds.extents + new Vector3(0.1f, 0.3f, 0.1f),
                _waterOverlapBuffer,
                Quaternion.identity,
                GameLayers.PlayerMask | GameLayers.TeammateMask | GameLayers.InteractableMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider col = _waterOverlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                RescueTarget rescue = col.GetComponentInParent<RescueTarget>();
                if (rescue != null && !rescue.IsRescued && !rescue.IsCarried)
                {
                    if (CanBounce(rescue.GetInstanceID()))
                    {
                        rescue.LaunchFromTrampoline(Vector3.up * 5.2f);
                        _signalBus?.Fire(new TrampolineBounceSignal(transform.position, 5.2f, isPlayer: false));
                    }
                    continue;
                }

                Rigidbody rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic && CanBounce(rb.GetInstanceID()))
                {
                    rb.AddForce(Vector3.up * 4.5f, ForceMode.VelocityChange);
                    _signalBus?.Fire(new TrampolineBounceSignal(transform.position, 4.5f, isPlayer: false));
                }
            }
        }

        public void OnRelayedTriggerEnter(Collider other)
        {
            TryBounceCollider(other);
        }

        public void OnRelayedTriggerStay(Collider other)
        {
            TryBounceCollider(other);
        }

        public void OnRelayedTriggerExit(Collider other)
        {
        }

        private void TryBounceCollider(Collider other)
        {
            if (other == null)
            {
                return;
            }

            FirstPersonMotor motor = other.GetComponentInParent<FirstPersonMotor>();
            if (motor != null)
            {
                if (!CanBounce(motor.GetInstanceID()))
                {
                    return;
                }

                Vector3 carryXZ = new Vector3(motor.ExternalVelocity.x, 0f, motor.ExternalVelocity.z);
                if (_inputReader != null)
                {
                    Vector2 move = _inputReader.MoveInput;
                    if (float.IsFinite(move.x) && float.IsFinite(move.y) && move.sqrMagnitude > 0.01f)
                    {
                        Vector3 forwardXZ = Vector3.ProjectOnPlane(motor.transform.forward, Vector3.up);
                        Vector3 rightXZ = Vector3.ProjectOnPlane(motor.transform.right, Vector3.up);
                        if (forwardXZ.sqrMagnitude > 0.001f) forwardXZ.Normalize();
                        if (rightXZ.sqrMagnitude > 0.001f) rightXZ.Normalize();
                        Vector3 wishXZ = (rightXZ * move.x + forwardXZ * move.y).normalized * 4.8f;
                        if (wishXZ.sqrMagnitude > carryXZ.sqrMagnitude)
                        {
                            carryXZ = wishXZ;
                        }
                    }
                }

                bool boosted = (_inputReader != null && _inputReader.IsAttackHeld) || !motor.IsGrounded;
                float launchSpeed = boosted ? playerBoostedBounceSpeed : playerGroundedBounceSpeed;
                motor.LaunchExternal(Vector3.up * launchSpeed + carryXZ);

                TriggerVisualSquash(0.4f);
                _signalBus?.Fire(new TrampolineBounceSignal(transform.position, launchSpeed, isPlayer: true));
                return;
            }

            TeammatePhysicsHybrid teammate = other.GetComponentInParent<TeammatePhysicsHybrid>();
            if (teammate != null)
            {
                if (!CanBounce(teammate.GetInstanceID()))
                {
                    return;
                }

                Rigidbody teammateRb = other.attachedRigidbody;
                float mass = teammateRb != null ? Mathf.Max(1f, teammateRb.mass) : 1f;
                Vector3 slightXZ = new Vector3(Random.Range(-1.4f, 1.4f), 0f, Random.Range(0.4f, 2.2f));
                teammate.ApplyImpulse((Vector3.up * teammateBounceSpeed + slightXZ) * mass, transform.position, gameObject);

                TriggerVisualSquash(0.36f);
                _signalBus?.Fire(new TrampolineBounceSignal(transform.position, teammateBounceSpeed, isPlayer: false));
                return;
            }

            RescueTarget rescueTarget = other.GetComponentInParent<RescueTarget>();
            if (rescueTarget != null && !rescueTarget.IsRescued && !rescueTarget.IsCarried)
            {
                if (!CanBounce(rescueTarget.GetInstanceID()))
                {
                    return;
                }

                Vector3 slightXZ = new Vector3(Random.Range(-1.1f, 1.1f), 0f, Random.Range(0.3f, 1.4f));
                rescueTarget.LaunchFromTrampoline(Vector3.up * propBounceSpeed + slightXZ);
                TriggerVisualSquash(0.32f);
                _signalBus?.Fire(new TrampolineBounceSignal(transform.position, propBounceSpeed, isPlayer: false));
                return;
            }

            Rigidbody rb = other.attachedRigidbody;
            if (rb != null && !rb.isKinematic)
            {
                if (!CanBounce(rb.GetInstanceID()))
                {
                    return;
                }

                Vector3 vel = rb.linearVelocity;
                if (vel.y < 0f)
                {
                    vel.y = 0f;
                    rb.linearVelocity = vel;
                }

                rb.AddForce(Vector3.up * propBounceSpeed, ForceMode.VelocityChange);
                TriggerVisualSquash(0.28f);
                _signalBus?.Fire(new TrampolineBounceSignal(transform.position, propBounceSpeed, isPlayer: false));
            }
        }

        private bool CanBounce(int instanceId)
        {
            float now = Time.time;
            int emptyOrOldestIndex = 0;
            float oldestTime = float.MaxValue;

            for (int i = 0; i < CooldownCapacity; i++)
            {
                if (_cooldowns[i].InstanceId == instanceId)
                {
                    if (now < _cooldowns[i].ReadyTime)
                    {
                        return false;
                    }

                    _cooldowns[i].ReadyTime = now + bounceCooldown;
                    return true;
                }

                if (_cooldowns[i].InstanceId == 0)
                {
                    emptyOrOldestIndex = i;
                    break;
                }

                if (_cooldowns[i].ReadyTime < oldestTime)
                {
                    oldestTime = _cooldowns[i].ReadyTime;
                    emptyOrOldestIndex = i;
                }
            }

            _cooldowns[emptyOrOldestIndex].InstanceId = instanceId;
            _cooldowns[emptyOrOldestIndex].ReadyTime = now + bounceCooldown;
            return true;
        }

        private void TriggerVisualSquash(float amount)
        {
            _squashAmount = Mathf.Max(_squashAmount, Mathf.Clamp(amount, 0f, 0.45f));
        }
    }
}
