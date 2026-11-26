using FlameAndBlame.Core;
using UnityEngine;
using UnityEngine.AI;
using Zenject;

namespace FlameAndBlame.Teammate
{
    [RequireComponent(typeof(NavMeshAgent), typeof(TeammatePhysicsHybrid))]
    public class TeammateAIController : MonoBehaviour
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform extinguisherArm;

        private NavMeshAgent _agent;
        private TeammatePhysicsHybrid _physics;
        private IFireRegistry _fireRegistry;
        private TeammateConfig _config;

        private IFireTarget _currentTarget;
        private float _retargetTimer;
        private float _waddlePhase;
        private NavMeshPath _pathCache;

        [Inject]
        public void Construct(IFireRegistry fireRegistry, TeammateConfig config)
        {
            _fireRegistry = fireRegistry;
            _config = config;
        }

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _physics = GetComponent<TeammatePhysicsHybrid>();
            _pathCache = new NavMeshPath();
        }

        private void Update()
        {
            if (_physics == null || _agent == null || _config == null)
            {
                return;
            }

            if (_physics.CurrentState != TeammatePhysicsHybrid.TeammateState.Walking)
            {
                if (visualRoot != null)
                {
                    visualRoot.localRotation = Quaternion.identity;
                }
                return;
            }

            if (!_agent.enabled || !_agent.isOnNavMesh)
            {
                return;
            }

            _agent.speed = _config.moveSpeed;
            _agent.stoppingDistance = _config.stoppingDistance;

            _retargetTimer -= Time.deltaTime;
            if (_retargetTimer <= 0f || _currentTarget == null || _currentTarget.IsExtinguished)
            {
                _retargetTimer = 1.1f;
                PickTarget();
            }

            if (_currentTarget != null)
            {
                _agent.SetDestination(_currentTarget.Position);
            }

            UpdateComedyAnimation();
        }

        private void PickTarget()
        {
            if (_fireRegistry == null || _fireRegistry.Fires.Count == 0)
            {
                _currentTarget = null;
                return;
            }

            IFireTarget bestReachable = null;
            float bestReachableScore = float.MaxValue;
            IFireTarget bestFallback = null;
            float bestFallbackScore = float.MaxValue;
            var fires = _fireRegistry.Fires;

            for (int i = 0; i < fires.Count; i++)
            {
                IFireTarget candidate = fires[i];
                if (candidate == null || candidate.IsExtinguished)
                {
                    continue;
                }

                float dist = Vector3.Distance(transform.position, candidate.Position);
                Vector3 queryPos = candidate.Position;
                if (NavMesh.SamplePosition(candidate.Position, out NavMeshHit navHit, 2.5f, NavMesh.AllAreas))
                {
                    queryPos = navHit.position;
                }

                _pathCache ??= new NavMeshPath();
                bool reachable = NavMesh.CalculatePath(transform.position, queryPos, NavMesh.AllAreas, _pathCache)
                                 && _pathCache.status == NavMeshPathStatus.PathComplete;

                if (reachable)
                {
                    if (dist < bestReachableScore)
                    {
                        bestReachableScore = dist;
                        bestReachable = candidate;
                    }
                }
                else if (dist < bestFallbackScore)
                {
                    bestFallbackScore = dist;
                    bestFallback = candidate;
                }
            }

            _currentTarget = bestReachable ?? bestFallback;
        }

        private void UpdateComedyAnimation()
        {
            float speed = _agent.velocity.magnitude;
            if (visualRoot != null)
            {
                if (speed > 0.25f)
                {
                    _waddlePhase += Time.deltaTime * 10f;
                    float roll = Mathf.Sin(_waddlePhase) * 6.5f;
                    visualRoot.localRotation = Quaternion.Euler(0f, 0f, roll);
                }
                else
                {
                    visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, Quaternion.identity, Time.deltaTime * 8f);
                }
            }

            if (extinguisherArm != null)
            {
                bool nearFire = _currentTarget != null &&
                                !_currentTarget.IsExtinguished &&
                                Vector3.Distance(transform.position, _currentTarget.Position) <= _config.stoppingDistance + 0.9f;
                float swing = nearFire ? Mathf.Sin(Time.time * 12f) * 28f : Mathf.Sin(Time.time * 3f) * 5f;
                extinguisherArm.localRotation = Quaternion.Euler(-20f + swing, 0f, 0f);
            }
        }
    }
}
