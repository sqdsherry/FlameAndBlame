using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Props
{
    [RequireComponent(typeof(Rigidbody))]
    public class GasCanisterProp : MonoBehaviour, IWaterInteractable
    {
        private enum CanisterState
        {
            Idle,
            Hissing,
            Exploded
        }

        [SerializeField] private float triggerImpactThreshold = 4.2f;
        [SerializeField] private float fuseDuration = 1.2f;
        [SerializeField] private float explosionRadius = 5.5f;
        [SerializeField] private float explosionForce = 22f;
        [SerializeField] private int explosionDamageDollars = 650;
        [SerializeField] private ParticleSystem hissParticles;
        [SerializeField] private Renderer bodyRenderer;

        private readonly Collider[] _overlapBuffer = new Collider[24];

        private IDamageService _damageService;
        private IBlameTrackerService _blameService;
        private SignalBus _signalBus;
        private Rigidbody _rb;
        private MaterialPropertyBlock _propBlock;

        private CanisterState _state = CanisterState.Idle;
        private float _fuseRemaining;
        private float _waterAccumulated;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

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

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _propBlock = new MaterialPropertyBlock();
            if (bodyRenderer == null)
            {
                bodyRenderer = GetComponentInChildren<Renderer>();
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (_state != CanisterState.Idle)
            {
                return;
            }

            _waterAccumulated += hitInfo.DeltaTime;
            if (_waterAccumulated >= 0.25f)
            {
                IgniteFuse();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_state != CanisterState.Idle || Time.timeSinceLevelLoad < 0.35f)
            {
                return;
            }

            if (collision.relativeVelocity.magnitude > triggerImpactThreshold)
            {
                IgniteFuse();
            }
        }

        public void IgniteFuse()
        {
            if (_state != CanisterState.Idle)
            {
                return;
            }

            _state = CanisterState.Hissing;
            _fuseRemaining = fuseDuration;

            if (hissParticles != null && !hissParticles.isPlaying)
            {
                hissParticles.Play();
            }

            if (_rb != null)
            {
                _rb.AddForce(Vector3.up * 3.5f + Random.insideUnitSphere * 1.5f, ForceMode.Impulse);
            }
        }

        private void FixedUpdate()
        {
            if (_state != CanisterState.Hissing)
            {
                return;
            }

            _fuseRemaining -= Time.fixedDeltaTime;

            if (_rb != null && !_rb.isKinematic)
            {
                _rb.AddForce(transform.up * 18f, ForceMode.Force);
                _rb.AddTorque(new Vector3(7f, 11f, -5f), ForceMode.Force);
            }

            if (_fuseRemaining <= 0f)
            {
                Explode();
            }
        }

        private void Explode()
        {
            _state = CanisterState.Exploded;

            if (hissParticles != null && hissParticles.isPlaying)
            {
                hissParticles.Stop();
            }

            Vector3 origin = transform.position;
            int hitCount = Physics.OverlapSphereNonAlloc(
                origin,
                explosionRadius,
                _overlapBuffer,
                GameLayers.SolidWaterMask | GameLayers.PlayerMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null || col.attachedRigidbody == _rb)
                {
                    continue;
                }

                IKnockbackReceiver knockback = col.GetComponentInParent<IKnockbackReceiver>();
                if (knockback != null)
                {
                    Vector3 targetCenter = col.bounds.center;
                    Vector3 delta = targetCenter - origin;
                    float dist = delta.magnitude;
                    float falloff = Mathf.Clamp01(1f - dist / explosionRadius);
                    Vector3 dir = dist > 0.05f ? delta.normalized : Vector3.up;
                    Vector3 launch = (dir + Vector3.up * 0.55f).normalized * (explosionForce * Mathf.Max(0.35f, falloff));
                    knockback.ApplyImpulse(launch, targetCenter, gameObject);
                }

                Rigidbody otherRb = col.attachedRigidbody;
                if (otherRb != null && !otherRb.isKinematic)
                {
                    otherRb.AddExplosionForce(explosionForce * 42f, origin, explosionRadius, 1.15f, ForceMode.Impulse);
                }

                GasCanisterProp otherCanister = col.GetComponentInParent<GasCanisterProp>();
                if (otherCanister != null && otherCanister != this)
                {
                    otherCanister.IgniteFuse();
                }

                IImpactBreakable impactBreakable = col.GetComponentInParent<IImpactBreakable>();
                if (impactBreakable != null)
                {
                    impactBreakable.ApplyImpactDamage(14f);
                }
            }

            if (bodyRenderer != null)
            {
                bodyRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, new Color(0.16f, 0.16f, 0.17f, 1f));
                bodyRenderer.SetPropertyBlock(_propBlock);
            }

            if (_blameService != null)
            {
                _blameService.RecordIncident(BlameCategory.Explosion, "Detonated Gas Canister", explosionDamageDollars, origin);
            }
            else
            {
                _damageService?.AddDamage(explosionDamageDollars, origin);
            }
            _signalBus?.Fire(new GasExplosionSignal(origin, explosionRadius));
        }
    }
}
