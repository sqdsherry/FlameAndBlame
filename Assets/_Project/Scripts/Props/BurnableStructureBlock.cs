using System.Collections.Generic;
using FlameAndBlame.Core;
using FlameAndBlame.Rescue;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Props
{
    public enum StructureBlockKind
    {
        FloorPanel,
        BridgePlank,
        PartitionWall,
        WoodenDoor,
        Barricade
    }

    public enum StructureState
    {
        Intact,
        CharredFragile,
        Collapsed
    }

    public class BurnableStructureBlock : MonoBehaviour, IChoppable, IWaterInteractable, IHeatReceiver, IImpactBreakable, IFireTarget
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Collider[] OverlapBuffer = new Collider[16];
        private static readonly Collider[] HeatOverlapBuffer = new Collider[32];
        private static readonly HashSet<RescueTarget> DroppedRescueCache = new HashSet<RescueTarget>();

        [Header("Structure Config")]
        [SerializeField] private StructureBlockKind kind = StructureBlockKind.PartitionWall;
        [SerializeField] private bool waterCanBreakIntact;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float heatThreshold = 1f;
        [SerializeField] private float burnThroughDuration = 16.0f;
        [SerializeField] private float autoCollapseDuration = 6.0f;
        [SerializeField] private int collapseBlameDollars = 2200;
        [SerializeField] private string collapseBlameLabel = "Structure Collapsed";

        [Header("References")]
        [SerializeField] private BoxCollider solidCollider;
        [SerializeField] private MeshRenderer[] intactRenderers;
        [SerializeField] private Rigidbody[] debrisPieces;
        [SerializeField] private ParticleSystem charSmokeParticles;
        [SerializeField] private ParticleSystem breakParticles;
        [SerializeField] private ParticleSystem blockFireParticles;
        [SerializeField] private GameObject fallenEmberPile;
        [SerializeField] private SphereCollider fallenEmberCollider;

        private IFireRegistry _fireRegistry;
        private FireConfig _fireConfig;
        private SignalBus _signalBus;
        private IBlameTrackerService _blameTracker;

        private MaterialPropertyBlock _propBlock;
        private Color[] _baseColors;
        private float _health;
        private float _heat;
        private float _burnThroughProgress;
        private float _charredBurnTimer;
        private float _fireIntensity;
        private float _fireImmuneUntil = -10f;
        private float _extinguishedAtTime = -10f;
        private float _lastHeatReceivedTime = -10f;
        private float _lastWaterHitTime = -10f;
        private float _nextHeatTransferTime;
        private float _debrisDeactivateAt = -1f;
        private bool _isBurning;
        private bool _debrisActive;
        private bool _fallenEmberActive;
        private Vector3 _fallenEmberPosition;

        public StructureBlockKind Kind => kind;
        public StructureState State { get; private set; } = StructureState.Intact;
        public bool WaterCanBreakIntact => waterCanBreakIntact;
        public bool IsCollapsed => State == StructureState.Collapsed;
        public float Heat01 => Mathf.Clamp01(_heat / Mathf.Max(0.01f, heatThreshold));
        public float BurnThrough01 => Mathf.Clamp01(_burnThroughProgress);

        public Vector3 Position => _fallenEmberActive
            ? _fallenEmberPosition
            : (solidCollider != null ? solidCollider.bounds.center : transform.position);
        public bool IsBurning => _isBurning;
        public bool IsExtinguished => !_isBurning;
        public bool HasEverBurned { get; private set; }
        public float Intensity => _fireIntensity;

        [Inject]
        public void Construct(
            [InjectOptional] IFireRegistry fireRegistry,
            [InjectOptional] FireConfig fireConfig,
            [InjectOptional] SignalBus signalBus,
            [InjectOptional] IBlameTrackerService blameTracker)
        {
            _fireRegistry = fireRegistry;
            _fireConfig = fireConfig;
            _signalBus = signalBus;
            _blameTracker = blameTracker;
        }

        private void Awake()
        {
            _health = maxHealth;
            _propBlock = new MaterialPropertyBlock();

            if (solidCollider == null)
            {
                solidCollider = GetComponent<BoxCollider>();
            }

            if (intactRenderers == null || intactRenderers.Length == 0)
            {
                intactRenderers = GetComponentsInChildren<MeshRenderer>(false);
            }

            if (fallenEmberCollider != null)
            {
                fallenEmberCollider.gameObject.layer = GameLayers.Fire;
            }

            CacheBaseColors();
            SetDebrisActive(false);
            SetFallenEmberActive(false);
        }

        private void Start()
        {
            _nextHeatTransferTime = Time.time + (_fireConfig != null ? _fireConfig.heatTransferInterval : 0.5f);
            _fireRegistry?.Register(this);
        }

        private void OnDestroy()
        {
            _fireRegistry?.Unregister(this);
        }

        private void Update()
        {
            if (_debrisActive && _debrisDeactivateAt > 0f && Time.time >= _debrisDeactivateAt)
            {
                SetDebrisActive(false);
                _debrisDeactivateAt = -1f;
            }

            if (!_isBurning && _heat <= 0f && !_debrisActive && State != StructureState.CharredFragile)
            {
                return;
            }

            if (State == StructureState.Collapsed && !_fallenEmberActive)
            {
                return;
            }

            if (_isBurning)
            {
                float regrowDelay = _fireConfig != null ? _fireConfig.regrowDelay : 1.8f;
                float regrowRate = _fireConfig != null ? _fireConfig.regrowRate : 0.16f;
                if (_fireIntensity < 1f && Time.time - _lastWaterHitTime >= regrowDelay)
                {
                    _fireIntensity = Mathf.Min(1f, _fireIntensity + regrowRate * Time.deltaTime);
                }

                if (State == StructureState.Intact)
                {
                    _burnThroughProgress = Mathf.Min(1f, _burnThroughProgress + Time.deltaTime / Mathf.Max(1f, burnThroughDuration));
                    if (_burnThroughProgress >= 1f)
                    {
                        EnterCharredFragile();
                    }
                }
                else if (State == StructureState.CharredFragile)
                {
                    _charredBurnTimer += Time.deltaTime;
                    if (_charredBurnTimer >= autoCollapseDuration)
                    {
                        Collapse(Vector3.down);
                        return;
                    }
                }

                if (State != StructureState.Collapsed)
                {
                    UpdateVisualTint();
                }

                float interval = _fireConfig != null ? _fireConfig.heatTransferInterval : 0.5f;
                if (Time.time >= _nextHeatTransferTime)
                {
                    _nextHeatTransferTime = Time.time + interval;
                    TransferHeatToNeighbors(interval);
                }
                return;
            }

            if (State == StructureState.Intact && _heat > 0f)
            {
                float interval = _fireConfig != null ? _fireConfig.heatTransferInterval : 0.5f;
                if (Time.time - _lastHeatReceivedTime > interval * 1.5f)
                {
                    float passiveCool = _fireConfig != null ? _fireConfig.passiveCoolingRate : 0.05f;
                    _heat = Mathf.Max(0f, _heat - passiveCool * Time.deltaTime);
                    if (_heat < 0.4f && charSmokeParticles != null && charSmokeParticles.isPlaying)
                    {
                        charSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                    UpdateVisualTint();
                }
            }
        }

        public void ConfigureEditor(
            StructureBlockKind blockKind,
            bool canWaterBreakIntact,
            float health,
            int blameDollars,
            string blameLabel,
            BoxCollider colliderRef,
            MeshRenderer[] renderers,
            Rigidbody[] debris,
            ParticleSystem charSmoke,
            ParticleSystem breakFx,
            ParticleSystem blockFire = null,
            GameObject emberPile = null,
            SphereCollider emberCollider = null)
        {
            kind = blockKind;
            waterCanBreakIntact = canWaterBreakIntact;
            maxHealth = health;
            collapseBlameDollars = blameDollars;
            collapseBlameLabel = blameLabel;
            solidCollider = colliderRef;
            intactRenderers = renderers;
            debrisPieces = debris;
            charSmokeParticles = charSmoke;
            breakParticles = breakFx;
            blockFireParticles = blockFire;
            fallenEmberPile = emberPile;
            fallenEmberCollider = emberCollider;
        }

        public void AdvanceBurnThrough(float amount01)
        {
            if (State != StructureState.Intact)
            {
                return;
            }

            _burnThroughProgress = Mathf.Clamp01(_burnThroughProgress + amount01);
            if (_burnThroughProgress >= 1f)
            {
                EnterCharredFragile();
            }
        }

        public void ApplyHeat(float heatAmount, Vector3 sourcePos)
        {
            if (State == StructureState.Collapsed || heatAmount <= 0f)
            {
                return;
            }

            if (Time.time < _fireImmuneUntil)
            {
                return;
            }

            if (State == StructureState.Intact)
            {
                _heat = Mathf.Min(heatThreshold, _heat + heatAmount);
                _lastHeatReceivedTime = Time.time;

                if (Heat01 >= 0.4f && charSmokeParticles != null && !charSmokeParticles.isPlaying)
                {
                    charSmokeParticles.Play();
                }

                UpdateVisualTint();

                if (_heat >= heatThreshold && !_isBurning)
                {
                    if (_fireRegistry == null || _fireRegistry.CanIgniteMoreFires)
                    {
                        IgniteBlock();
                    }
                }
            }
            else if (State == StructureState.CharredFragile && !_isBurning)
            {
                if (_fireRegistry == null || _fireRegistry.CanIgniteMoreFires)
                {
                    IgniteBlock();
                }
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (State == StructureState.Collapsed && (!_fallenEmberActive || !_isBurning))
            {
                return;
            }

            if (_isBurning)
            {
                float extinguishHealth = _fireConfig != null ? Mathf.Max(0.1f, _fireConfig.defaultExtinguishHealth) : 1f;
                float reduction = (hitInfo.ExtinguishPower * hitInfo.DeltaTime) / extinguishHealth;
                _fireIntensity = Mathf.Max(0f, _fireIntensity - reduction);
                _lastWaterHitTime = Time.time;

                float coolRate = _fireConfig != null ? _fireConfig.waterCoolingRate : 1.0f;
                _heat = Mathf.Max(0f, _heat - coolRate * hitInfo.DeltaTime);
                if (charSmokeParticles != null && !charSmokeParticles.isPlaying)
                {
                    charSmokeParticles.Play();
                }
                if (State != StructureState.Collapsed)
                {
                    UpdateVisualTint();
                }

                if (_fireIntensity <= 0.001f)
                {
                    _fireIntensity = 0f;
                    _isBurning = false;
                    _extinguishedAtTime = Time.time;
                    float immunity = _fireConfig != null ? _fireConfig.extinguishedImmunityDuration : 40f;
                    _fireImmuneUntil = Time.time + immunity;

                    if (blockFireParticles != null && blockFireParticles.isPlaying)
                    {
                        blockFireParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }

                    if (charSmokeParticles != null && charSmokeParticles.isPlaying)
                    {
                        charSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }

                    if (fallenEmberCollider != null)
                    {
                        fallenEmberCollider.enabled = false;
                    }

                    if (_fallenEmberActive)
                    {
                        TintFallenEmberPile(extinguished: true);
                    }

                    if (State != StructureState.Collapsed)
                    {
                        UpdateVisualTint();
                    }

                    _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: true);
                }
                return;
            }

            if (State == StructureState.CharredFragile)
            {
                if (Time.time - _extinguishedAtTime < 0.4f)
                {
                    return;
                }

                // Continuous water jet collapses a charred fragile block after flame is suppressed
                _health -= 60f * hitInfo.DeltaTime;
                if (_health <= 0f)
                {
                    Collapse(hitInfo.Direction);
                }
                return;
            }

            if (waterCanBreakIntact)
            {
                _health -= 55f * hitInfo.DeltaTime;
                if (_health <= 0f)
                {
                    Collapse(hitInfo.Direction);
                }
            }
            else if (_heat > 0f)
            {
                float coolRate = _fireConfig != null ? _fireConfig.waterCoolingRate : 1.0f;
                _heat = Mathf.Max(0f, _heat - coolRate * hitInfo.DeltaTime);
                if (Heat01 < 0.4f && charSmokeParticles != null && charSmokeParticles.isPlaying)
                {
                    charSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                UpdateVisualTint();
            }
        }

        public void OnAxeChop(Vector3 hitPoint, Vector3 hitDirection, float damage, GameObject attacker)
        {
            if (State == StructureState.Collapsed)
            {
                return;
            }

            if (State == StructureState.CharredFragile)
            {
                Collapse(hitDirection);
                return;
            }

            _health -= Mathf.Max(1f, damage);
            if (_health <= 0f)
            {
                Collapse(hitDirection);
            }
        }

        public void ApplyImpactDamage(float impactSpeed)
        {
            if (State == StructureState.Collapsed)
            {
                return;
            }

            if (State == StructureState.CharredFragile && impactSpeed > 4.5f)
            {
                Collapse(Vector3.down);
            }
        }

        private void EnterCharredFragile()
        {
            State = StructureState.CharredFragile;
            _health = 35f;
            UpdateVisualTint();

            if (charSmokeParticles != null && !charSmokeParticles.isPlaying)
            {
                charSmokeParticles.Play();
            }

            _signalBus?.Fire(new StructureCharredSignal(transform.position));
        }

        private void IgniteBlock()
        {
            if (_isBurning || State == StructureState.Collapsed)
            {
                return;
            }

            _isBurning = true;
            HasEverBurned = true;
            _fireIntensity = 0.75f;
            _lastWaterHitTime = Time.time;
            float interval = _fireConfig != null ? _fireConfig.heatTransferInterval : 0.5f;
            _nextHeatTransferTime = Time.time + interval;

            if (blockFireParticles != null && !blockFireParticles.isPlaying)
            {
                blockFireParticles.Play();
            }

            if (charSmokeParticles != null && !charSmokeParticles.isPlaying)
            {
                charSmokeParticles.Play();
            }

            UpdateVisualTint();
            _signalBus?.Fire(new FireIgnitedSignal(Position));
            _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: false);
        }

        private void TransferHeatToNeighbors(float interval)
        {
            Vector3 center = Position;
            Vector3 extents = solidCollider != null ? solidCollider.bounds.extents : Vector3.one * 0.5f;
            float halfMaxExtent = Mathf.Max(extents.x, Mathf.Max(extents.y, extents.z));
            float baseRadius = _fireConfig != null ? _fireConfig.heatTransferRadius : 5.2f;
            float effectiveRadius = Mathf.Max(baseRadius, halfMaxExtent + 2.8f);

            int count = Physics.OverlapSphereNonAlloc(
                center,
                effectiveRadius,
                HeatOverlapBuffer,
                GameLayers.FireMask | GameLayers.EnvironmentMask,
                QueryTriggerInteraction.Collide);

            float heatPerSec = _fireConfig != null ? _fireConfig.heatPerSecondToNeighbors : 0.28f;
            float heatAmount = heatPerSec * interval * Mathf.Clamp01(_fireIntensity);
            if (heatAmount <= 0f)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                Collider col = HeatOverlapBuffer[i];
                if (col == null || col == solidCollider)
                {
                    continue;
                }

                IHeatReceiver receiver = col.GetComponentInParent<IHeatReceiver>();
                if (receiver != null && !ReferenceEquals(receiver, this))
                {
                    receiver.ApplyHeat(heatAmount, center);
                }
            }
        }

        private void Collapse(Vector3 impulseDir)
        {
            if (State == StructureState.Collapsed)
            {
                return;
            }

            bool wasBurning = _isBurning;
            bool dropFallenEmbers = wasBurning && fallenEmberPile != null;
            Bounds preCollapseBounds = solidCollider != null
                ? solidCollider.bounds
                : new Bounds(transform.position, Vector3.zero);
            Vector3 preCollapseCenter = preCollapseBounds.center;

            State = StructureState.Collapsed;

            if (solidCollider != null && solidCollider.enabled)
            {
                // Identify the actual support while adjacent surfaces and this panel can both be queried.
                DropStandingRescueTargets(preCollapseBounds);
                solidCollider.enabled = false;
            }

            if (intactRenderers != null)
            {
                for (int i = 0; i < intactRenderers.Length; i++)
                {
                    if (intactRenderers[i] != null)
                    {
                        intactRenderers[i].enabled = false;
                    }
                }
            }

            if (dropFallenEmbers)
            {
                Vector3 floorPos = new Vector3(preCollapseCenter.x, 0.05f, preCollapseCenter.z);
                if (Physics.Raycast(preCollapseCenter + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 25f, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
                {
                    floorPos = hit.point + Vector3.up * 0.05f;
                }

                _fallenEmberPosition = floorPos;
                _fallenEmberActive = true;
                fallenEmberPile.transform.position = floorPos;
                SetFallenEmberActive(true);
                TintFallenEmberPile(extinguished: false);

                if (blockFireParticles != null)
                {
                    blockFireParticles.transform.position = floorPos + Vector3.up * 0.06f;
                    var fireShape = blockFireParticles.shape;
                    fireShape.scale = new Vector3(0.95f, 0.35f, 0.95f);
                    if (!blockFireParticles.isPlaying)
                    {
                        blockFireParticles.Play();
                    }
                }

                if (charSmokeParticles != null)
                {
                    charSmokeParticles.transform.position = floorPos + Vector3.up * 0.12f;
                    var smokeShape = charSmokeParticles.shape;
                    smokeShape.scale = new Vector3(0.95f, 0.35f, 0.95f);
                }
            }
            else
            {
                _isBurning = false;
                _fireIntensity = 0f;

                if (blockFireParticles != null && blockFireParticles.isPlaying)
                {
                    blockFireParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                if (charSmokeParticles != null && charSmokeParticles.isPlaying)
                {
                    charSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }

                if (wasBurning)
                {
                    _fireRegistry?.NotifyFireStateChanged(this, extinguishedNow: true);
                }
            }

            if (breakParticles != null)
            {
                breakParticles.Play();
            }

            LaunchDebris(impulseDir, dropFallenEmbers);

            BlameCategory category = (kind == StructureBlockKind.Barricade || kind == StructureBlockKind.WoodenDoor)
                ? BlameCategory.Barricade
                : BlameCategory.Structural;

            _blameTracker?.RecordIncident(category, collapseBlameLabel, collapseBlameDollars, transform.position);
            _signalBus?.Fire(new StructureCollapsedSignal(transform.position, collapseBlameDollars));

            if (kind == StructureBlockKind.FloorPanel || kind == StructureBlockKind.BridgePlank)
            {
                _signalBus?.Fire(new FloorBreachedSignal(transform.position, collapseBlameDollars));
            }
        }

        private void DropStandingRescueTargets(Bounds bounds)
        {
            Vector3 center = bounds.center + Vector3.up * (bounds.extents.y + 0.7f);
            Vector3 halfExtents = new Vector3(bounds.extents.x, 0.9f, bounds.extents.z);

            int count = Physics.OverlapBoxNonAlloc(
                center,
                halfExtents,
                OverlapBuffer,
                Quaternion.identity,
                GameLayers.InteractableMask,
                QueryTriggerInteraction.Ignore);

            DroppedRescueCache.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider col = OverlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                RescueTarget target = col.GetComponentInParent<RescueTarget>();
                if (target != null && target.State == RescueTarget.RescueState.Waiting &&
                    DroppedRescueCache.Add(target) && target.GetStandingSupport() == solidCollider)
                {
                    target.ApplyImpulse(Vector3.down * 2.5f, center, gameObject);
                }
            }
        }

        private void LaunchDebris(Vector3 impulseDir, bool charred = false)
        {
            if (debrisPieces == null || debrisPieces.Length == 0)
            {
                return;
            }

            SetDebrisActive(true);
            _debrisDeactivateAt = Time.time + 8.0f;

            Vector3 dir = impulseDir.sqrMagnitude > 0.01f ? impulseDir.normalized : Vector3.down;
            for (int i = 0; i < debrisPieces.Length; i++)
            {
                Rigidbody rb = debrisPieces[i];
                if (rb == null)
                {
                    continue;
                }

                if (charred && _propBlock != null)
                {
                    MeshRenderer mr = rb.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.GetPropertyBlock(_propBlock);
                        _propBlock.SetColor(BaseColorId, new Color(0.14f, 0.10f, 0.09f, 1f));
                        _propBlock.SetColor(EmissionColorId, new Color(0.75f, 0.18f, 0.02f, 1f));
                        mr.SetPropertyBlock(_propBlock);
                    }
                }

                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                Vector3 scatter = new Vector3(
                    Random.Range(-1.5f, 1.5f),
                    Random.Range(0.5f, 2.2f),
                    Random.Range(-1.5f, 1.5f));
                rb.AddForce((dir * 3.5f) + scatter, ForceMode.VelocityChange);
                rb.AddTorque(Random.insideUnitSphere * 4.5f, ForceMode.VelocityChange);
            }
        }

        private void SetDebrisActive(bool active)
        {
            _debrisActive = active;
            if (debrisPieces == null)
            {
                return;
            }

            for (int i = 0; i < debrisPieces.Length; i++)
            {
                if (debrisPieces[i] != null)
                {
                    debrisPieces[i].gameObject.SetActive(active);
                }
            }
        }

        private void CacheBaseColors()
        {
            if (intactRenderers == null)
            {
                return;
            }

            _baseColors = new Color[intactRenderers.Length];
            for (int i = 0; i < intactRenderers.Length; i++)
            {
                MeshRenderer r = intactRenderers[i];
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId))
                {
                    _baseColors[i] = r.sharedMaterial.GetColor(BaseColorId);
                }
                else
                {
                    _baseColors[i] = Color.white;
                }
            }
        }

        private void SetFallenEmberActive(bool active)
        {
            if (fallenEmberPile != null)
            {
                fallenEmberPile.SetActive(active);
            }

            if (fallenEmberCollider != null)
            {
                fallenEmberCollider.enabled = active;
            }
        }

        private void TintFallenEmberPile(bool extinguished)
        {
            if (fallenEmberPile == null || _propBlock == null)
            {
                return;
            }

            MeshRenderer[] renderers = fallenEmberPile.GetComponentsInChildren<MeshRenderer>(true);
            Color baseCol = extinguished ? new Color(0.08f, 0.08f, 0.08f, 1f) : new Color(0.14f, 0.10f, 0.09f, 1f);
            Color emission = extinguished ? Color.black : new Color(1.1f, 0.28f, 0.03f, 1f);

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, baseCol);
                _propBlock.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_propBlock);
            }
        }

        private void UpdateVisualTint()
        {
            if (intactRenderers == null || _propBlock == null)
            {
                return;
            }

            float t = Heat01;
            float charBlend = State == StructureState.CharredFragile
                ? Mathf.Lerp(0.75f, 1.0f, Mathf.Clamp01(_charredBurnTimer / Mathf.Max(0.1f, autoCollapseDuration)))
                : (_isBurning ? Mathf.Max(0.45f, _burnThroughProgress * 0.75f) : (t > 0.15f ? Mathf.Clamp01((t - 0.15f) / 0.85f) * 0.45f : 0f));
            Color charColor = new Color(0.08f, 0.07f, 0.07f, 1f);
            float pulse = 0.78f + 0.34f * Mathf.Sin(Time.time * 7.5f);
            Color emission;
            if (State == StructureState.CharredFragile || _isBurning)
            {
                emission = new Color(1.15f, 0.30f, 0.04f, 1f) * pulse;
            }
            else if (t >= 0.4f)
            {
                float emberT = Mathf.Clamp01((t - 0.4f) / 0.6f);
                emission = Color.Lerp(new Color(0.20f, 0.04f, 0.0f, 1f), new Color(1.0f, 0.24f, 0.03f, 1f), emberT) * pulse;
            }
            else
            {
                emission = Color.black;
            }

            for (int i = 0; i < intactRenderers.Length; i++)
            {
                MeshRenderer r = intactRenderers[i];
                if (r == null)
                {
                    continue;
                }

                Color baseCol = (_baseColors != null && i < _baseColors.Length) ? _baseColors[i] : Color.white;
                r.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, Color.Lerp(baseCol, charColor, charBlend));
                _propBlock.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_propBlock);
            }
        }
    }
}
