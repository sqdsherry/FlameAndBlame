using FlameAndBlame.Core;
using FlameAndBlame.Props;
using FlameAndBlame.Rescue;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Tools
{
    public class FireAxeTool : MonoBehaviour
    {
        [SerializeField] private Transform aimCamera;
        [SerializeField] private GameObject ownerObject;

        private IInputReader _inputReader;
        private AxeConfig _config;
        private SignalBus _signalBus;
        private IBlameTrackerService _blameService;

        private MeshRenderer[] _renderers;
        private Quaternion _restLocalRotation;
        private float _cooldownTimer;
        private float _swingAnimTimer;

        public bool IsEquipped { get; private set; }

        [Inject]
        public void Construct(
            IInputReader inputReader,
            AxeConfig config,
            SignalBus signalBus,
            [InjectOptional] IBlameTrackerService blameService = null)
        {
            _inputReader = inputReader;
            _config = config;
            _signalBus = signalBus;
            _blameService = blameService;
        }

        private void Awake()
        {
            _restLocalRotation = transform.localRotation;
            _renderers = GetComponentsInChildren<MeshRenderer>(true);
            SetEquipped(false);
        }

        public void ConfigureEditor(Transform cam, GameObject owner)
        {
            aimCamera = cam;
            ownerObject = owner;
        }

        public void SetEquipped(bool equipped)
        {
            IsEquipped = equipped;
            if (_renderers == null)
            {
                _renderers = GetComponentsInChildren<MeshRenderer>(true);
            }

            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null)
                {
                    _renderers[i].enabled = equipped;
                }
            }

            if (!equipped)
            {
                _swingAnimTimer = 0f;
                transform.localRotation = _restLocalRotation;
            }
        }

        private void Update()
        {
            if (!IsEquipped || _config == null)
            {
                return;
            }

            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
            }

            if (_swingAnimTimer > 0f)
            {
                _swingAnimTimer -= Time.deltaTime;
                float t = 1f - Mathf.Clamp01(_swingAnimTimer / 0.24f);
                float angle = Mathf.Sin(t * Mathf.PI) * 68f;
                transform.localRotation = _restLocalRotation * Quaternion.Euler(angle, -angle * 0.25f, 0f);
            }
            else
            {
                transform.localRotation = _restLocalRotation;
            }

            if (_inputReader != null && _inputReader.IsAttackHeld && _cooldownTimer <= 0f)
            {
                PerformChop();
            }
        }

        public void PerformChop()
        {
            if (_config == null)
            {
                return;
            }

            _cooldownTimer = _config.chopCooldown;
            _swingAnimTimer = 0.24f;

            Transform cam = aimCamera != null ? aimCamera : transform;
            Vector3 origin = cam.position;
            Vector3 dir = cam.forward;

            bool hitAnything = Physics.SphereCast(
                origin,
                _config.chopRadius,
                dir,
                out RaycastHit hit,
                _config.chopRange,
                GameLayers.SolidWaterMask,
                QueryTriggerInteraction.Ignore);

            if (!hitAnything)
            {
                _signalBus?.Fire(new AxeSwungSignal(false, origin + dir * _config.chopRange, false));
                return;
            }

            bool hitWood = false;
            GameObject attacker = ownerObject != null ? ownerObject : gameObject;

            IChoppable choppable = hit.collider.GetComponentInParent<IChoppable>();
            if (choppable != null)
            {
                choppable.OnAxeChop(hit.point, dir, _config.chopBarricadeDamage, attacker);
                hitWood = true;
            }
            else
            {
                IImpactBreakable breakable = hit.collider.GetComponentInParent<IImpactBreakable>();
                if (breakable != null)
                {
                    breakable.ApplyImpactDamage(12f);
                    hitWood = true;
                }
                else
                {
                    GasCanisterProp canister = hit.collider.GetComponentInParent<GasCanisterProp>();
                    if (canister != null)
                    {
                        canister.IgniteFuse();
                    }
                    else
                    {
                        RescueTarget rescue = hit.collider.GetComponentInParent<RescueTarget>();
                        if (rescue != null)
                        {
                            rescue.ApplyAxeBonk(dir * _config.rescueBonkImpulse + Vector3.up * 4f, hit.point);
                        }
                        else if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                        {
                            hit.rigidbody.WakeUp();
                            hit.rigidbody.AddForceAtPosition(dir * _config.propHitImpulse, hit.point, ForceMode.Impulse);
                        }
                    }
                }
            }

            _signalBus?.Fire(new AxeSwungSignal(true, hit.point, hitWood));
        }
    }
}
