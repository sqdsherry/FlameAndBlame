using FlameAndBlame.Core;
using FlameAndBlame.Rescue;
using FlameAndBlame.Teammate;
using UnityEngine;
using UnityEngine.AI;
using Zenject;

namespace FlameAndBlame.Props
{
    public class BreakableFloorSection : MonoBehaviour, IWaterInteractable
    {
        [SerializeField] private MeshRenderer intactRenderer;
        [SerializeField] private BoxCollider intactCollider;
        [SerializeField] private NavMeshObstacle navObstacle;
        [SerializeField] private ParticleSystem breakParticles;
        [SerializeField] private Rigidbody[] debrisPieces;

        [SerializeField] private float maxIntegrity = 100f;
        [SerializeField] private float waterDamagePerSecond = 85f;
        [SerializeField] private float impactThreshold = 5.5f;
        [SerializeField] private float impactDamageMultiplier = 18f;
        [SerializeField] private int breakDamageDollars = 380;

        private readonly Collider[] _occupantOverlapBuffer = new Collider[16];
        private readonly int[] _seenTargetIds = new int[16];

        private IDamageService _damageService;
        private SignalBus _signalBus;
        private MaterialPropertyBlock _propBlock;
        private Color _intactBaseColor = new Color(0.62f, 0.44f, 0.27f, 1f);
        private Vector3 _rendererBaseLocalPos;

        private float _integrity;
        private float _lastImpactTime = -10f;
        private float _shakeTimer;
        private bool _isBroken;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public bool IsBroken => _isBroken;
        public float IntegrityNormalized => maxIntegrity > 0f ? Mathf.Clamp01(_integrity / maxIntegrity) : 0f;
        public NavMeshObstacle NavObstacle => navObstacle;

        [Inject]
        public void Construct(IDamageService damageService, SignalBus signalBus)
        {
            _damageService = damageService;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            _integrity = Mathf.Max(1f, maxIntegrity);
            _propBlock = new MaterialPropertyBlock();

            if (intactRenderer == null)
            {
                intactRenderer = GetComponent<MeshRenderer>();
            }
            if (intactCollider == null)
            {
                intactCollider = GetComponent<BoxCollider>();
            }
            if (navObstacle == null)
            {
                navObstacle = GetComponent<NavMeshObstacle>();
            }

            if (navObstacle != null)
            {
                navObstacle.carving = true;
                navObstacle.enabled = false;
            }

            if (intactRenderer != null)
            {
                _rendererBaseLocalPos = intactRenderer.transform.localPosition;
                if (intactRenderer.sharedMaterial != null && intactRenderer.sharedMaterial.HasProperty(BaseColorId))
                {
                    _intactBaseColor = intactRenderer.sharedMaterial.GetColor(BaseColorId);
                }
            }

            if (debrisPieces != null)
            {
                for (int i = 0; i < debrisPieces.Length; i++)
                {
                    if (debrisPieces[i] != null)
                    {
                        debrisPieces[i].isKinematic = true;
                        debrisPieces[i].useGravity = false;
                        debrisPieces[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        private void Update()
        {
            if (_isBroken || intactRenderer == null || _shakeTimer <= 0f)
            {
                return;
            }

            _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.deltaTime);
            if (_shakeTimer > 0f && intactRenderer.transform != transform)
            {
                float amp = 0.03f * (_shakeTimer / 0.14f);
                intactRenderer.transform.localPosition = _rendererBaseLocalPos + new Vector3(
                    Mathf.Sin(Time.time * 65f) * amp,
                    -amp * 0.5f,
                    Mathf.Cos(Time.time * 58f) * amp);
            }
            else if (intactRenderer.transform != transform)
            {
                intactRenderer.transform.localPosition = _rendererBaseLocalPos;
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (_isBroken)
            {
                return;
            }

            ApplyRawDamage(waterDamagePerSecond * hitInfo.DeltaTime);
        }

        public void ApplyImpactDamage(float impactSpeed)
        {
            if (_isBroken || impactSpeed <= impactThreshold || Time.time - _lastImpactTime < 0.15f)
            {
                return;
            }

            _lastImpactTime = Time.time;
            float dmg = (impactSpeed - impactThreshold) * impactDamageMultiplier;
            ApplyRawDamage(dmg);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_isBroken || Time.timeSinceLevelLoad < 0.35f)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            if (speed > impactThreshold)
            {
                ApplyImpactDamage(speed);
            }
        }

        private void ApplyRawDamage(float amount)
        {
            if (_isBroken || amount <= 0f)
            {
                return;
            }

            _integrity = Mathf.Max(0f, _integrity - amount);
            _shakeTimer = 0.14f;
            UpdateDamageTint();

            if (_integrity <= 0f)
            {
                BreakSection();
            }
        }

        private void UpdateDamageTint()
        {
            if (intactRenderer == null)
            {
                return;
            }

            float ratio = IntegrityNormalized;
            Color damagedColor = Color.Lerp(new Color(0.24f, 0.16f, 0.10f, 1f), _intactBaseColor, ratio);
            intactRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, damagedColor);
            intactRenderer.SetPropertyBlock(_propBlock);
        }

        public void BreakSection()
        {
            if (_isBroken)
            {
                return;
            }

            _isBroken = true;

            Vector3 center = intactCollider != null ? intactCollider.bounds.center : transform.position;
            Vector3 extents = intactCollider != null ? intactCollider.bounds.extents : new Vector3(1.5f, 0.1f, 1.5f);

            if (intactCollider != null)
            {
                intactCollider.enabled = false;
            }

            if (intactRenderer != null)
            {
                intactRenderer.enabled = false;
            }

            if (navObstacle != null)
            {
                navObstacle.carving = true;
                navObstacle.enabled = true;
            }

            int occupantHits = Physics.OverlapBoxNonAlloc(
                center + Vector3.up * 1.1f,
                new Vector3(extents.x, 1.2f, extents.z),
                _occupantOverlapBuffer,
                Quaternion.identity,
                GameLayers.TeammateMask | GameLayers.InteractableMask,
                QueryTriggerInteraction.Ignore);

            int seenCount = 0;
            for (int i = 0; i < occupantHits; i++)
            {
                Collider col = _occupantOverlapBuffer[i];
                if (col == null)
                {
                    continue;
                }

                TeammatePhysicsHybrid bob = col.GetComponentInParent<TeammatePhysicsHybrid>();
                if (bob != null)
                {
                    int id = bob.GetInstanceID();
                    if (!ContainsSeenId(id, seenCount))
                    {
                        if (seenCount < _seenTargetIds.Length) _seenTargetIds[seenCount++] = id;
                        float mass = bob.RagdollRig != null ? bob.RagdollRig.TotalMass : 45f;
                        bob.ApplyImpulse(Vector3.down * (5.5f * mass), center, gameObject);
                    }
                    continue;
                }

                RescueTarget rescue = col.GetComponentInParent<RescueTarget>();
                if (rescue != null && !rescue.IsRescued && !rescue.IsCarried)
                {
                    int id = rescue.GetInstanceID();
                    if (!ContainsSeenId(id, seenCount))
                    {
                        if (seenCount < _seenTargetIds.Length) _seenTargetIds[seenCount++] = id;
                        rescue.ApplyImpulse(Vector3.down * (4.5f * rescue.MassKg), center, gameObject);
                    }
                }
            }

            if (debrisPieces != null)
            {
                for (int i = 0; i < debrisPieces.Length; i++)
                {
                    Rigidbody piece = debrisPieces[i];
                    if (piece == null)
                    {
                        continue;
                    }

                    piece.transform.SetParent(null, true);
                    piece.gameObject.SetActive(true);
                    piece.isKinematic = false;
                    piece.useGravity = true;
                    piece.AddForce(
                        new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(-4.5f, -1.5f), Random.Range(-2.2f, 2.2f)),
                        ForceMode.VelocityChange);
                    piece.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
                }
            }

            if (breakParticles != null)
            {
                breakParticles.Play();
            }

            _damageService?.AddDamage(breakDamageDollars, center);
            _signalBus?.Fire(new FloorBreachedSignal(center, breakDamageDollars));
        }

        private bool ContainsSeenId(int id, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_seenTargetIds[i] == id)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
