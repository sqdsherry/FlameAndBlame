using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Props
{
    public class ChopableBarricade : MonoBehaviour, IChoppable, IWaterInteractable
    {
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private BoxCollider solidCollider;
        [SerializeField] private MeshRenderer[] plankRenderers;
        [SerializeField] private Rigidbody[] debrisPieces;
        [SerializeField] private ParticleSystem splinterParticles;

        private IBlameTrackerService _blameService;
        private SignalBus _signalBus;
        private AxeConfig _axeConfig;
        private float _health;
        private float _shakeTimer;
        private Vector3 _baseLocalPos;
        private bool _isBroken;

        public bool IsBroken => _isBroken;

        [Inject]
        public void Construct(
            [InjectOptional] IBlameTrackerService blameService = null,
            SignalBus signalBus = null,
            [InjectOptional] AxeConfig axeConfig = null)
        {
            _blameService = blameService;
            _signalBus = signalBus;
            _axeConfig = axeConfig;
        }

        private void Awake()
        {
            _health = Mathf.Max(1f, maxHealth);
            _baseLocalPos = transform.localPosition;
            if (solidCollider == null) solidCollider = GetComponent<BoxCollider>();
            if (debrisPieces != null)
            {
                for (int i = 0; i < debrisPieces.Length; i++)
                {
                    if (debrisPieces[i] != null)
                    {
                        debrisPieces[i].isKinematic = true;
                        debrisPieces[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        public void ConfigureEditor(BoxCollider col, MeshRenderer[] planks, Rigidbody[] debris, ParticleSystem particles)
        {
            solidCollider = col;
            plankRenderers = planks;
            debrisPieces = debris;
            splinterParticles = particles;
        }

        private void Update()
        {
            if (_isBroken || _shakeTimer <= 0f)
            {
                return;
            }

            _shakeTimer -= Time.deltaTime;
            float offset = Mathf.Sin(Time.time * 55f) * 0.03f * Mathf.Clamp01(_shakeTimer / 0.15f);
            transform.localPosition = _baseLocalPos + new Vector3(offset, 0f, offset * 0.5f);
            if (_shakeTimer <= 0f)
            {
                transform.localPosition = _baseLocalPos;
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (_isBroken)
            {
                return;
            }

            // Water does not break wooden barricades — only rattles them slightly.
            _shakeTimer = 0.08f;
        }

        public void OnAxeChop(Vector3 hitPoint, Vector3 hitDirection, float damage, GameObject attacker)
        {
            if (_isBroken)
            {
                return;
            }

            _health -= Mathf.Max(1f, damage);
            _shakeTimer = 0.16f;

            if (splinterParticles != null)
            {
                splinterParticles.transform.position = hitPoint;
                splinterParticles.Play();
            }

            if (_health <= 0f)
            {
                BreakBarricade(hitPoint, hitDirection);
            }
        }

        private void BreakBarricade(Vector3 hitPoint, Vector3 hitDirection)
        {
            _isBroken = true;
            transform.localPosition = _baseLocalPos;

            if (solidCollider != null)
            {
                solidCollider.enabled = false;
            }

            if (plankRenderers != null)
            {
                for (int i = 0; i < plankRenderers.Length; i++)
                {
                    if (plankRenderers[i] != null)
                    {
                        plankRenderers[i].enabled = false;
                    }
                }
            }

            if (debrisPieces != null)
            {
                for (int i = 0; i < debrisPieces.Length; i++)
                {
                    Rigidbody piece = debrisPieces[i];
                    if (piece == null) continue;
                    piece.gameObject.SetActive(true);
                    piece.isKinematic = false;
                    piece.WakeUp();
                    Vector3 scatter = (hitDirection + Vector3.up * 0.45f + Random.insideUnitSphere * 0.5f).normalized * Random.Range(3.5f, 7.5f);
                    piece.AddForce(scatter, ForceMode.Impulse);
                    piece.AddTorque(Random.insideUnitSphere * 6f, ForceMode.Impulse);
                }
            }

            int cost = _axeConfig != null ? _axeConfig.barricadeBlameDollars : 180;
            _blameService?.RecordIncident(BlameCategory.Barricade, "Chopped Barricade", cost, hitPoint);
            _signalBus?.Fire(new FloorBreachedSignal(hitPoint, cost));
        }
    }
}
