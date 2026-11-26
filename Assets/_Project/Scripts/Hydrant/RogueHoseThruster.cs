using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Hydrant
{
    [RequireComponent(typeof(Rigidbody))]
    public class RogueHoseThruster : MonoBehaviour
    {
        [SerializeField] private Transform muzzlePoint;

        private Rigidbody _rb;
        private HydrantConfig _config;
        private float _remainingDuration;
        private float _noiseSeed;

        public bool IsActive { get; private set; }

        [Inject]
        public void Construct(HydrantConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _noiseSeed = Random.Range(0f, 100f);
        }

        public void Activate(float duration)
        {
            IsActive = true;
            _remainingDuration = Mathf.Max(0.25f, duration);
            _noiseSeed = Random.Range(0f, 100f);
        }

        public void Deactivate()
        {
            IsActive = false;
            _remainingDuration = 0f;
        }

        private void FixedUpdate()
        {
            if (!IsActive || _config == null || _rb == null || _rb.isKinematic)
            {
                return;
            }

            _remainingDuration -= Time.fixedDeltaTime;
            if (_remainingDuration <= 0f)
            {
                Deactivate();
                return;
            }

            Vector3 thrustOrigin = muzzlePoint != null ? muzzlePoint.position : transform.position;
            Vector3 thrustDir = muzzlePoint != null ? -muzzlePoint.forward : -transform.forward;

            _rb.AddForceAtPosition(thrustDir * _config.rogueThrustForce, thrustOrigin, ForceMode.Force);

            float t = Time.time * 6.5f + _noiseSeed;
            Vector3 chaoticTorque = new Vector3(
                Mathf.PerlinNoise(t, 0.3f) - 0.5f,
                Mathf.PerlinNoise(0.7f, t) - 0.5f,
                Mathf.PerlinNoise(t, t * 0.5f) - 0.5f
            ) * (_config.rogueTorqueStrength * 2f);

            _rb.AddTorque(chaoticTorque, ForceMode.Force);
        }
    }
}
