using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Fire
{
    public enum FireNodeState
    {
        Dormant,
        HeatingUp,
        Burning,
        Extinguished
    }

    [RequireComponent(typeof(SphereCollider))]
    public class FireNode : MonoBehaviour, IWaterInteractable, IFireTarget, IHeatReceiver
    {
        private static readonly Vector3 DefaultRecoveryPosition = new Vector3(1f, 1.2f, -15.5f);

        [SerializeField] private ParticleSystem fireParticles;
        [SerializeField] private ParticleSystem smokeParticles;
        [SerializeField] private ParticleSystem steamParticles;
        [SerializeField] private Light fireLight;
        [SerializeField] private float initialIntensity = 1f;
        [SerializeField] private float baseLightIntensity = 3.5f;
        [SerializeField] private bool startsDormant;
        [SerializeField] private Vector3 recoveryPosition = DefaultRecoveryPosition;

        private readonly Collider[] _spreadBuffer = new Collider[16];

        private IFireRegistry _fireRegistry;
        private FireConfig _config;
        private SignalBus _signalBus;
        private SphereCollider _collider;
        private Rigidbody _hostBody;
        private Quaternion _recoveryRotation;
        private Vector3 _recoveryScale;

        private float _lastWaterHitTime = -10f;
        private float _lastHeatReceivedTime = -10f;
        private float _immuneUntil = -10f;
        private float _nextHeatTransferTime;
        private float _heat;
        private float _flickerOffset;

        public Vector3 Position => transform.position;
        public FireNodeState State { get; private set; }
        public bool IsBurning => State == FireNodeState.Burning;
        public bool IsExtinguished => State != FireNodeState.Burning;
        public bool HasEverBurned { get; private set; }
        public float Intensity { get; private set; }
        public float Heat01 => Mathf.Clamp01(_heat);

        [Inject]
        public void Construct(
            IFireRegistry fireRegistry,
            FireConfig config,
            [InjectOptional] SignalBus signalBus)
        {
            _fireRegistry = fireRegistry;
            _config = config;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            _collider = GetComponent<SphereCollider>();
            _collider.isTrigger = true;
            _flickerOffset = Random.Range(0f, 50f);

            _hostBody = _collider.attachedRigidbody;
            Quaternion rotation = transform.rotation;
            _recoveryRotation = GameLayers.IsValidFirePose(Vector3.zero, rotation) ? rotation : Quaternion.identity;
            if (!GameLayers.IsValidFirePose(recoveryPosition, Quaternion.identity))
            {
                recoveryPosition = DefaultRecoveryPosition;
            }

            Vector3 scale = transform.lossyScale;
            _recoveryScale = float.IsFinite(scale.x) && float.IsFinite(scale.y) && float.IsFinite(scale.z)
                && scale.x != 0f && scale.y != 0f && scale.z != 0f ? scale : Vector3.one;
        }

        private void Start()
        {
            if (startsDormant)
            {
                State = FireNodeState.Dormant;
                HasEverBurned = false;
                Intensity = 0f;
                _heat = 0f;
            }
            else
            {
                State = FireNodeState.Burning;
                HasEverBurned = true;
                Intensity = Mathf.Clamp01(initialIntensity);
                _heat = 1f;
                if (Intensity <= 0f)
                {
                    State = FireNodeState.Extinguished;
                }
            }

            _nextHeatTransferTime = Time.time + (_config != null ? _config.heatTransferInterval : 0.6f);

            _fireRegistry?.Register(this);
            ApplyVisualState();
        }

        private void OnDestroy()
        {
            _fireRegistry?.Unregister(this);
        }

        public void ConfigureEditor(
            ParticleSystem fireFx,
            ParticleSystem smokeFx,
            ParticleSystem steamFx,
            Light lightRef,
            float startIntensity,
            float lightIntensity,
            bool dormant,
            Vector3 fallbackPosition)
        {
            fireParticles = fireFx;
            smokeParticles = smokeFx;
            steamParticles = steamFx;
            fireLight = lightRef;
            initialIntensity = startIntensity;
            baseLightIntensity = lightIntensity;
            startsDormant = dormant;
            recoveryPosition = fallbackPosition;
        }

        public void ApplyHeat(float heatAmount, Vector3 sourcePos)
        {
            if (heatAmount <= 0f || State == FireNodeState.Burning)
            {
                return;
            }

            if (State == FireNodeState.Extinguished && Time.time < _immuneUntil)
            {
                return;
            }

            if (State == FireNodeState.Dormant || State == FireNodeState.Extinguished)
            {
                State = FireNodeState.HeatingUp;
                ApplyVisualState();
            }

            _heat = Mathf.Min(1f, _heat + heatAmount);
            _lastHeatReceivedTime = Time.time;

            if (_heat >= 1f && (_fireRegistry == null || _fireRegistry.CanIgniteMoreFires))
            {
                IgniteFromHeat();
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (steamParticles != null && !steamParticles.isPlaying)
            {
                steamParticles.Play();
            }

            if (State == FireNodeState.HeatingUp)
            {
                float cooling = _config != null ? _config.waterCoolingRate : 0.90f;
                _heat = Mathf.Max(0f, _heat - cooling * hitInfo.DeltaTime);
                if (_heat <= 0.001f)
                {
                    _heat = 0f;
                    State = FireNodeState.Dormant;
                    ApplyVisualState();
                }
                return;
            }

            if (State != FireNodeState.Burning)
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
                _heat = 0f;
                State = FireNodeState.Extinguished;
                float immunity = _config != null ? _config.extinguishedImmunityDuration : 40f;
                _immuneUntil = Time.time + immunity;
                ApplyVisualState();
                _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: true);
            }
        }

        public void Reignite(float startIntensity = 0.45f)
        {
            if (State == FireNodeState.Burning)
            {
                return;
            }

            State = FireNodeState.Burning;
            HasEverBurned = true;
            Intensity = Mathf.Clamp01(startIntensity);
            _heat = 1f;
            _lastWaterHitTime = Time.time;
            ApplyVisualState();
            _signalBus?.Fire(new FireIgnitedSignal(transform.position));
            _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: false);
        }

        private void IgniteFromHeat()
        {
            State = FireNodeState.Burning;
            HasEverBurned = true;
            Intensity = 0.65f;
            _heat = 1f;
            _lastWaterHitTime = Time.time;
            _nextHeatTransferTime = Time.time + (_config != null ? _config.heatTransferInterval : 0.6f);
            ApplyVisualState();
            _signalBus?.Fire(new FireIgnitedSignal(transform.position));
            _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: false);
        }

        private void Update()
        {
            if (_config == null)
            {
                return;
            }

            if (State == FireNodeState.HeatingUp)
            {
                if (Time.time - _lastHeatReceivedTime > _config.heatTransferInterval * 1.5f)
                {
                    _heat = Mathf.Max(0f, _heat - _config.passiveCoolingRate * Time.deltaTime);
                    if (_heat <= 0.001f)
                    {
                        _heat = 0f;
                        State = FireNodeState.Dormant;
                        ApplyVisualState();
                    }
                }
                return;
            }

            if (State != FireNodeState.Burning)
            {
                return;
            }

            if (Intensity < 1f && Time.time - _lastWaterHitTime >= _config.regrowDelay)
            {
                Intensity = Mathf.Min(1f, Intensity + _config.regrowRate * Time.deltaTime);
            }

            UpdateActiveFlicker();
        }

        private void FixedUpdate()
        {
            if (!GameLayers.IsValidFirePose(transform.position, transform.rotation) ||
                (_hostBody != null && !GameLayers.IsValidFirePose(_hostBody.position, _hostBody.rotation)))
            {
                transform.SetParent(null, false);
                transform.localScale = _recoveryScale;
                transform.SetPositionAndRotation(recoveryPosition, _recoveryRotation);
                _hostBody = null;
                Physics.SyncTransforms();
            }

            if (_config != null && IsBurning &&
                Intensity >= _config.spreadIntensityThreshold && Time.time >= _nextHeatTransferTime)
            {
                _nextHeatTransferTime = Time.time + _config.heatTransferInterval;
                TransferHeatToNeighbors();
            }
        }

        private void TransferHeatToNeighbors()
        {
            int count = Physics.OverlapSphereNonAlloc(
                transform.position,
                _config.heatTransferRadius,
                _spreadBuffer,
                GameLayers.FireMask | GameLayers.EnvironmentMask,
                QueryTriggerInteraction.Collide);

            float heatAmount = _config.heatPerSecondToNeighbors * _config.heatTransferInterval * Intensity;
            for (int i = 0; i < count; i++)
            {
                Collider col = _spreadBuffer[i];
                if (col == null || col == _collider)
                {
                    continue;
                }

                IHeatReceiver receiver = col.GetComponentInParent<IHeatReceiver>();
                if (receiver != null && !ReferenceEquals(receiver, this))
                {
                    receiver.ApplyHeat(heatAmount, transform.position);
                }
            }
        }

        private void ApplyVisualState()
        {
            switch (State)
            {
                case FireNodeState.Dormant:
                case FireNodeState.Extinguished:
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
                    break;

                case FireNodeState.HeatingUp:
                    if (fireParticles != null)
                    {
                        fireParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }

                    if (smokeParticles != null && !smokeParticles.isPlaying)
                    {
                        smokeParticles.Play();
                    }

                    if (fireLight != null)
                    {
                        fireLight.enabled = false;
                    }
                    break;

                case FireNodeState.Burning:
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
                    break;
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
