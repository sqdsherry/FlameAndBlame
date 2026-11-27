using FlameAndBlame.Core;
using UnityEngine;
using UnityEngine.AI;
using Zenject;

namespace FlameAndBlame.Teammate
{
    [RequireComponent(typeof(CapsuleCollider), typeof(Rigidbody), typeof(NavMeshAgent))]
    public class TeammatePhysicsHybrid : MonoBehaviour, IKnockbackReceiver
    {
        public enum TeammateState
        {
            Walking,
            Tumbling,
            Recovering
        }

        [SerializeField] private ParticleSystem dizzyStarsParticles;
        [SerializeField] private float colliderBottomOffset = 0.05f;

        private Rigidbody _rb;
        private NavMeshAgent _agent;
        private CapsuleCollider _collider;
        private TeammateConfig _config;
        private SignalBus _signalBus;

        private float _tumbleTimer;
        private float _recoverTimer;
        private float _lastKnockbackSignalTime = -10f;
        private Vector3 _recoverStartPos;
        private Vector3 _recoverTargetPos;
        private Quaternion _recoverStartRot;
        private Quaternion _recoverTargetRot;

        public TeammateState CurrentState { get; private set; } = TeammateState.Walking;

        [Inject]
        public void Construct(TeammateConfig config, SignalBus signalBus)
        {
            _config = config;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _agent = GetComponent<NavMeshAgent>();
            _collider = GetComponent<CapsuleCollider>();

            EnterWalkingImmediate();
        }

        public void ApplyImpulse(Vector3 impulse, Vector3 worldHitPoint, GameObject source = null)
        {
            if (_rb == null || _agent == null)
            {
                return;
            }

            if (!float.IsFinite(impulse.x) || !float.IsFinite(impulse.y) || !float.IsFinite(impulse.z))
            {
                return;
            }

            if (CurrentState != TeammateState.Tumbling)
            {
                EnterTumblingState();
            }

            _rb.AddForce(impulse, ForceMode.Impulse);
            _rb.AddTorque(Random.insideUnitSphere * 14f, ForceMode.Impulse);

            if (Time.time - _lastKnockbackSignalTime > 0.35f)
            {
                _lastKnockbackSignalTime = Time.time;
                _signalBus?.Fire(new TeammateKnockedBackSignal(worldHitPoint));
            }
        }

        private void EnterTumblingState()
        {
            CurrentState = TeammateState.Tumbling;
            _tumbleTimer = 0f;
            _agent.enabled = false;
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.constraints = RigidbodyConstraints.None;

            if (dizzyStarsParticles != null && !dizzyStarsParticles.isPlaying)
            {
                dizzyStarsParticles.Play();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (CurrentState != TeammateState.Walking || _config == null || Time.timeSinceLevelLoad < 0.35f)
            {
                return;
            }

            if (collision.rigidbody != null &&
                collision.gameObject.layer == GameLayers.InteractableProp &&
                collision.relativeVelocity.magnitude > _config.propKnockbackVelocityThreshold)
            {
                Vector3 contact = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
                Vector3 away = (transform.position - collision.transform.position + Vector3.up * 0.45f).normalized;
                float speed = Mathf.Clamp(collision.relativeVelocity.magnitude * 0.9f, 4.5f, 11f) * _rb.mass;
                ApplyImpulse(away * speed, contact, collision.gameObject);
            }
        }

        private void Update()
        {
            if (_config == null)
            {
                return;
            }

            if (CurrentState == TeammateState.Walking)
            {
                if (Time.timeSinceLevelLoad > 0.25f)
                {
                    bool hasGround = Physics.Raycast(
                        transform.position + Vector3.up * 0.5f,
                        Vector3.down,
                        1.45f,
                        GameLayers.EnvironmentMask,
                        QueryTriggerInteraction.Ignore);

                    if (!hasGround)
                    {
                        EnterTumblingState();
                        _rb.AddForce(Vector3.down * 1.5f, ForceMode.VelocityChange);
                    }
                }
            }
            else if (CurrentState == TeammateState.Tumbling)
            {
                _tumbleTimer += Time.deltaTime;
                bool settled = _tumbleTimer >= _config.minTumbleDuration &&
                               _rb.linearVelocity.magnitude < _config.settleSpeed;

                if (settled || _tumbleTimer >= _config.maxTumbleDuration)
                {
                    BeginRecovery();
                }
            }
            else if (CurrentState == TeammateState.Recovering)
            {
                _recoverTimer += Time.deltaTime;
                float duration = Mathf.Max(0.05f, _config.recoverDuration);
                float t = Mathf.Clamp01(_recoverTimer / duration);

                transform.position = Vector3.Lerp(_recoverStartPos, _recoverTargetPos, t);
                transform.rotation = Quaternion.Slerp(_recoverStartRot, _recoverTargetRot, t);

                if (t >= 1f)
                {
                    FinishRecovery();
                }
            }
        }

        private void BeginRecovery()
        {
            CurrentState = TeammateState.Recovering;
            _recoverTimer = 0f;

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.isKinematic = true;
            _rb.useGravity = false;

            _recoverStartPos = transform.position;
            _recoverStartRot = transform.rotation;
            _recoverTargetRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            Vector3 rayOrigin = transform.position + Vector3.up * 1.0f;
            Vector3 groundPos = transform.position;
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 12.0f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                groundPos = hit.point + Vector3.up * colliderBottomOffset;
            }
            else
            {
                groundPos.y = colliderBottomOffset;
            }

            _recoverTargetPos = groundPos;
        }

        private void FinishRecovery()
        {
            Vector3 fallbackPos = new Vector3(0f, 0f, -2f);
            Vector3 navPoint = _recoverTargetPos;
            if (NavMesh.SamplePosition(_recoverTargetPos, out NavMeshHit hit, 4.5f, NavMesh.AllAreas))
            {
                navPoint = hit.position;
            }
            else if (NavMesh.SamplePosition(fallbackPos, out NavMeshHit centerHit, 8.0f, NavMesh.AllAreas))
            {
                navPoint = centerHit.position;
            }
            else
            {
                navPoint = fallbackPos;
            }

            transform.position = navPoint;
            transform.rotation = _recoverTargetRot;

            if (dizzyStarsParticles != null && dizzyStarsParticles.isPlaying)
            {
                dizzyStarsParticles.Stop();
            }

            _agent.enabled = true;
            _agent.Warp(navPoint);
            CurrentState = TeammateState.Walking;
        }

        private void EnterWalkingImmediate()
        {
            CurrentState = TeammateState.Walking;
            _rb.isKinematic = true;
            _rb.useGravity = false;
            _agent.enabled = true;
        }
    }
}
