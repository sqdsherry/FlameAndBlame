using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Fire
{
    [RequireComponent(typeof(SphereCollider))]
    public class FireNode : MonoBehaviour, IWaterInteractable, IFireTarget
    {
        [SerializeField] private ParticleSystem fireParticles;
        [SerializeField] private ParticleSystem smokeParticles;
        [SerializeField] private ParticleSystem steamParticles;
        [SerializeField] private Light fireLight;
        [SerializeField] private float initialIntensity = 1f;
        [SerializeField] private float baseLightIntensity = 3.5f;

        private readonly Collider[] _spreadBuffer = new Collider[12];

        private IFireRegistry _fireRegistry;
        private FireConfig _config;
        private SphereCollider _collider;

        private float _lastWaterHitTime = -10f;
        private float _lastExtinguishedTime = -100f;
        private float _nextSpreadCheckTime;
        private float _flickerOffset;

        public Vector3 Position => transform.position;
        public bool IsExtinguished { get; private set; }
        public float Intensity { get; private set; }

        [Inject]
        public void Construct(IFireRegistry fireRegistry, FireConfig config)
        {
            _fireRegistry = fireRegistry;
            _config = config;
        }

        private void Awake()
        {
            _collider = GetComponent<SphereCollider>();
            _collider.isTrigger = true;
            _flickerOffset = Random.Range(0f, 50f);
        }

        private void Start()
        {
            Intensity = Mathf.Clamp01(initialIntensity);
            IsExtinguished = Intensity <= 0f;
            _nextSpreadCheckTime = Time.time + (_config != null ? _config.spreadInterval : 4f);

            _fireRegistry?.Register(this);
            ApplyVisualState();
        }

        private void OnDestroy()
        {
            _fireRegistry?.Unregister(this);
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (steamParticles != null && !steamParticles.isPlaying)
            {
                steamParticles.Play();
            }

            if (IsExtinguished)
            {
                return;
            }

            float health = _config != null ? Mathf.Max(0.1f, _config.defaultExtinguishHealth) : 1f;
            float reduction = (hitInfo.ExtinguishPower * hitInfo.DeltaTime) / health;
            Intensity = Mathf.Max(0f, Intensity - reduction);
            _lastWaterHitTime = Time.time;

            if (Intensity <= 0.001f)
            {
                Intensity = 0f;
                IsExtinguished = true;
                _lastExtinguishedTime = Time.time;
                ApplyVisualState();
                _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: true);
            }
        }

        public void Reignite(float startIntensity = 0.45f)
        {
            if (!IsExtinguished)
            {
                return;
            }

            IsExtinguished = false;
            Intensity = Mathf.Clamp01(startIntensity);
            _lastWaterHitTime = Time.time;
            ApplyVisualState();
            _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: false);
        }

        private void Update()
        {
            if (IsExtinguished || _config == null)
            {
                return;
            }

            if (Intensity < 1f && Time.time - _lastWaterHitTime >= _config.regrowDelay)
            {
                Intensity = Mathf.Min(1f, Intensity + _config.regrowRate * Time.deltaTime);
            }

            if (Intensity >= _config.spreadIntensityThreshold && Time.time >= _nextSpreadCheckTime)
            {
                _nextSpreadCheckTime = Time.time + _config.spreadInterval;
                TrySpreadToNeighbor();
            }

            UpdateActiveFlicker();
        }

        private void TrySpreadToNeighbor()
        {
            int count = Physics.OverlapSphereNonAlloc(
                transform.position,
                _config.spreadRadius,
                _spreadBuffer,
                GameLayers.FireMask,
                QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                Collider col = _spreadBuffer[i];
                if (col == null || col == _collider)
                {
                    continue;
                }

                FireNode neighbor = col.GetComponent<FireNode>();
                if (neighbor != null && neighbor.IsExtinguished && Time.time - neighbor._lastExtinguishedTime > 7.5f)
                {
                    neighbor.Reignite(0.4f);
                    break;
                }
            }
        }

        private void ApplyVisualState()
        {
            if (IsExtinguished)
            {
                if (fireParticles != null)
                {
                    fireParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }

                if (smokeParticles != null)
                {
                    smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }

                if (fireLight != null)
                {
                    fireLight.enabled = false;
                }
            }
            else
            {
                if (fireParticles != null && !fireParticles.isPlaying)
                {
                    fireParticles.Play();
                }

                if (smokeParticles != null && !smokeParticles.isPlaying)
                {
                    smokeParticles.Play();
                }

                if (fireLight != null)
                {
                    fireLight.enabled = true;
                }

                UpdateActiveFlicker();
            }
        }

        private void UpdateActiveFlicker()
        {
            float scale = Mathf.Lerp(0.35f, 1.15f, Intensity);
            if (fireParticles != null)
            {
                fireParticles.transform.localScale = Vector3.one * scale;
            }

            if (fireLight != null && fireLight.enabled)
            {
                float flicker = 0.82f + Mathf.PerlinNoise(Time.time * 11f + _flickerOffset, 0.5f) * 0.36f;
                fireLight.intensity = baseLightIntensity * Intensity * flicker;
            }
        }
    }
}
