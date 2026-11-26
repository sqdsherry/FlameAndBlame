using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Props
{
    [RequireComponent(typeof(Rigidbody))]
    public class PropImpactReporter : MonoBehaviour
    {
        [SerializeField] private int maxDamageValue = 350;
        [SerializeField] private float impactThreshold = 2.8f;
        [SerializeField] private float damagePerUnitSpeed = 28f;

        private IDamageService _damageService;
        private SignalBus _signalBus;
        private int _remainingDamage;
        private float _lastReportTime = -10f;

        [Inject]
        public void Construct(IDamageService damageService, SignalBus signalBus)
        {
            _damageService = damageService;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            _remainingDamage = Mathf.Max(0, maxDamageValue);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (Time.timeSinceLevelLoad < 0.35f)
            {
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed <= impactThreshold || Time.time - _lastReportTime < 0.18f)
            {
                return;
            }

            _lastReportTime = Time.time;
            Vector3 contactPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            _signalBus?.Fire(new PropImpactSignal(contactPoint, impactSpeed));

            if (_remainingDamage <= 0)
            {
                return;
            }

            int delta = Mathf.RoundToInt((impactSpeed - impactThreshold) * damagePerUnitSpeed);
            delta = Mathf.Clamp(delta, 15, _remainingDamage);
            _remainingDamage -= delta;
            _damageService?.AddDamage(delta, contactPoint);
        }
    }
}
