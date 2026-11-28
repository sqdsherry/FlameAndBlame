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

    public class BurnableStructureBlock : MonoBehaviour, IChoppable, IWaterInteractable, IHeatReceiver, IImpactBreakable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Collider[] OverlapBuffer = new Collider[16];
        private static readonly HashSet<RescueTarget> DroppedRescueCache = new HashSet<RescueTarget>();

        [Header("Structure Config")]
        [SerializeField] private StructureBlockKind kind = StructureBlockKind.PartitionWall;
        [SerializeField] private bool waterCanBreakIntact;
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float heatThreshold = 1f;
        [SerializeField] private int collapseBlameDollars = 2200;
        [SerializeField] private string collapseBlameLabel = "Structure Collapsed";

        [Header("References")]
        [SerializeField] private BoxCollider solidCollider;
        [SerializeField] private MeshRenderer[] intactRenderers;
        [SerializeField] private Rigidbody[] debrisPieces;
        [SerializeField] private ParticleSystem charSmokeParticles;
        [SerializeField] private ParticleSystem breakParticles;

        private SignalBus _signalBus;
        private IBlameTrackerService _blameTracker;

        private MaterialPropertyBlock _propBlock;
        private Color[] _baseColors;
        private float _health;
        private float _heat;
        private float _debrisDeactivateAt = -1f;
        private bool _debrisActive;

        public StructureBlockKind Kind => kind;
        public StructureState State { get; private set; } = StructureState.Intact;
        public bool WaterCanBreakIntact => waterCanBreakIntact;
        public bool IsCollapsed => State == StructureState.Collapsed;
        public float Heat01 => Mathf.Clamp01(_heat / Mathf.Max(0.01f, heatThreshold));

        [Inject]
        public void Construct(
            [InjectOptional] SignalBus signalBus,
            [InjectOptional] IBlameTrackerService blameTracker)
        {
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

            CacheBaseColors();
            SetDebrisActive(false);
        }

        private void Update()
        {
            if (_debrisActive && _debrisDeactivateAt > 0f && Time.time >= _debrisDeactivateAt)
            {
                SetDebrisActive(false);
                _debrisDeactivateAt = -1f;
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
            ParticleSystem breakFx)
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
        }

        public void ApplyHeat(float heatAmount, Vector3 sourcePos)
        {
            if (State != StructureState.Intact || heatAmount <= 0f)
            {
                return;
            }

            _heat = Mathf.Min(heatThreshold, _heat + heatAmount);
            UpdateVisualTint();

            if (_heat >= heatThreshold)
            {
                EnterCharredFragile();
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (State == StructureState.Collapsed)
            {
                return;
            }

            if (State == StructureState.CharredFragile)
            {
                // ~0.35s of continuous water jet collapses a charred fragile block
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
                _heat = Mathf.Max(0f, _heat - 0.9f * hitInfo.DeltaTime);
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
                return;
            }

            if (waterCanBreakIntact && impactSpeed > 7.5f)
            {
                Collapse(Vector3.down);
            }
        }

        private void EnterCharredFragile()
        {
            State = StructureState.CharredFragile;
            _health = 20f;
            UpdateVisualTint();

            if (charSmokeParticles != null && !charSmokeParticles.isPlaying)
            {
                charSmokeParticles.Play();
            }

            _signalBus?.Fire(new StructureCharredSignal(transform.position));
        }

        private void Collapse(Vector3 impulseDir)
        {
            if (State == StructureState.Collapsed)
            {
                return;
            }

            State = StructureState.Collapsed;

            if (solidCollider != null)
            {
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

            if (charSmokeParticles != null && charSmokeParticles.isPlaying)
            {
                charSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            DropStandingRescueTargets();

            if (breakParticles != null)
            {
                breakParticles.Play();
            }

            LaunchDebris(impulseDir);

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

        private void DropStandingRescueTargets()
        {
            if (solidCollider == null)
            {
                return;
            }

            Bounds b = solidCollider.bounds;
            Vector3 center = b.center + Vector3.up * 0.7f;
            Vector3 halfExtents = new Vector3(
                Mathf.Max(0.4f, b.extents.x),
                0.9f,
                Mathf.Max(0.4f, b.extents.z));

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
                if (target != null && DroppedRescueCache.Add(target))
                {
                    target.ApplyImpulse(Vector3.down * 2.5f, center, gameObject);
                }
            }
        }

        private void LaunchDebris(Vector3 impulseDir)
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

        private void UpdateVisualTint()
        {
            if (intactRenderers == null || _propBlock == null)
            {
                return;
            }

            float t = Heat01;
            Color charColor = new Color(0.12f, 0.09f, 0.08f, 1f);
            Color emission = State == StructureState.CharredFragile
                ? new Color(1.1f, 0.28f, 0.04f, 1f)
                : Color.Lerp(Color.black, new Color(0.45f, 0.10f, 0.01f, 1f), t);

            for (int i = 0; i < intactRenderers.Length; i++)
            {
                MeshRenderer r = intactRenderers[i];
                if (r == null)
                {
                    continue;
                }

                Color baseCol = (_baseColors != null && i < _baseColors.Length) ? _baseColors[i] : Color.white;
                r.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, Color.Lerp(baseCol, charColor, t));
                _propBlock.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_propBlock);
            }
        }
    }
}
