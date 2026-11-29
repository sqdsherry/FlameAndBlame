using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Props
{
    [RequireComponent(typeof(Rigidbody))]
    public class PropImpactReporter : MonoBehaviour
    {
        [SerializeField] private int maxDamageValue = 350;
        [SerializeField] private float impactThreshold = 4.2f;
        [SerializeField] private float damagePerUnitSpeed = 12f;
        [SerializeField] private float reportCooldownSeconds = 1.25f;
        [SerializeField] private int maxDeltaPerHit = 120;
        [SerializeField] private BlameCategory blameCategory = BlameCategory.Property;
        [SerializeField] private string blameLabel = "Wrecked Furniture";

        private IDamageService _damageService;
        private IBlameTrackerService _blameService;
        private SignalBus _signalBus;
        private int _remainingDamage;
        private float _lastReportTime = -10f;

        [Inject]
        public void Construct(
            IDamageService damageService,
            SignalBus signalBus,
            [InjectOptional] IBlameTrackerService blameService = null)
        {
            _damageService = damageService;
            _signalBus = signalBus;
            _blameService = blameService;
        }

        public void ConfigureBlame(BlameCategory category, string label, int maxValue)
        {
            blameCategory = category;
            blameLabel = string.IsNullOrEmpty(label) ? "Wrecked Furniture" : label;
            maxDamageValue = Mathf.Max(0, maxValue);
            _remainingDamage = maxDamageValue;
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
            if (impactSpeed <= impactThreshold || Time.time - _lastReportTime < reportCooldownSeconds)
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
            delta = Mathf.Clamp(delta, 10, Mathf.Min(maxDeltaPerHit, _remainingDamage));
            _remainingDamage -= delta;
            if (_blameService != null)
            {
                _blameService.RecordIncident(blameCategory, blameLabel, delta, contactPoint);
            }
            else
            {
                _damageService?.AddDamage(delta, contactPoint);
            }
        }
    }
}
