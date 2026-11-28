using FlameAndBlame.Core;
using FlameAndBlame.Rescue;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Player
{
    public class PlayerInteractionController : MonoBehaviour
    {
        [SerializeField] private Transform carryHoldPivot;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private float interactDistance = 3.5f;

        private IInputReader _inputReader;
        private SignalBus _signalBus;
        private RescueConfig _rescueConfig;
        private FirstPersonMotor _motor;

        private RescueTarget _carriedTarget;
        private string _lastPrompt = string.Empty;

        public RescueTarget CarriedTarget => _carriedTarget;
        public bool HasCarriedTarget => _carriedTarget != null;

        [Inject]
        public void Construct(
            IInputReader inputReader,
            SignalBus signalBus,
            RescueConfig rescueConfig,
            FirstPersonMotor motor)
        {
            _inputReader = inputReader;
            _signalBus = signalBus;
            _rescueConfig = rescueConfig;
            _motor = motor;
        }

        private void Awake()
        {
            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null)
                {
                    cameraTransform = cam.transform;
                }
            }
        }

        private void Start()
        {
            if (_inputReader != null)
            {
                _inputReader.OnInteractPressed += HandleInteractPressed;
            }
        }

        private void OnDestroy()
        {
            if (_inputReader != null)
            {
                _inputReader.OnInteractPressed -= HandleInteractPressed;
            }
        }

        private void Update()
        {
            string prompt = string.Empty;
            if (_carriedTarget != null)
            {
                prompt = $"Press [E] to Throw {_carriedTarget.DisplayName}";
            }
            else if (TryFindInteractable(out IInteractable interactable))
            {
                prompt = interactable.PromptText;
            }
            else if (TryGetBlockedStructureHint(out string hint))
            {
                prompt = hint;
            }

            if (prompt != _lastPrompt)
            {
                _lastPrompt = prompt;
                _signalBus?.Fire(new InteractionPromptSignal(prompt));
            }
        }

        private bool TryGetBlockedStructureHint(out string hint)
        {
            hint = string.Empty;
            if (cameraTransform == null)
            {
                return false;
            }

            if (Physics.Raycast(
                cameraTransform.position,
                cameraTransform.forward,
                out RaycastHit hit,
                interactDistance + 0.5f,
                GameLayers.EnvironmentMask | GameLayers.InteractableMask,
                QueryTriggerInteraction.Ignore))
            {
                Props.BurnableStructureBlock block = hit.collider.GetComponentInParent<Props.BurnableStructureBlock>();
                if (block != null && !block.IsCollapsed && !block.WaterCanBreakIntact)
                {
                    if (block.Kind == Props.StructureBlockKind.WoodenDoor ||
                        block.Kind == Props.StructureBlockKind.Barricade ||
                        block.Kind == Props.StructureBlockKind.PartitionWall)
                    {
                        hint = "Blocked! Press [2] for Fire Axe (or Burn)";
                        return true;
                    }
                }
            }

            return false;
        }

        public bool TryPickupRescueTarget(RescueTarget target)
        {
            if (target == null || _carriedTarget != null || carryHoldPivot == null)
            {
                return false;
            }

            _carriedTarget = target;
            target.Carry(carryHoldPivot);

            float speedMult = _rescueConfig != null ? _rescueConfig.GetCarrySpeedMultiplier(target.Kind) : 1f;
            _motor?.SetCarrySpeedMultiplier(speedMult);
            return true;
        }

        public RescueTarget DetachCarriedTargetForRescue()
        {
            if (_carriedTarget == null)
            {
                return null;
            }

            RescueTarget target = _carriedTarget;
            _carriedTarget = null;
            _motor?.SetCarrySpeedMultiplier(1f);
            return target;
        }

        public void SetReferences(Transform carryPivot, Transform camTransform)
        {
            carryHoldPivot = carryPivot;
            cameraTransform = camTransform;
        }

        private void HandleInteractPressed()
        {
            if (_carriedTarget != null)
            {
                ThrowCarriedTarget();
                return;
            }

            if (TryFindInteractable(out IInteractable interactable))
            {
                interactable.Interact(gameObject);
            }
        }

        private void ThrowCarriedTarget()
        {
            if (_carriedTarget == null)
            {
                return;
            }

            RescueTarget target = _carriedTarget;
            _carriedTarget = null;
            _motor?.SetCarrySpeedMultiplier(1f);

            Transform cam = cameraTransform != null ? cameraTransform : transform;
            float throwSpeed = _rescueConfig != null ? _rescueConfig.GetThrowSpeed(target.Kind) : 10f;
            Vector3 throwVelocity = cam.forward * throwSpeed + Vector3.up * 2.4f;
            target.Throw(throwVelocity, cam);
        }

        private bool TryFindInteractable(out IInteractable interactable)
        {
            interactable = null;
            Transform originTransform = cameraTransform != null ? cameraTransform : transform;
            Ray ray = new Ray(originTransform.position, originTransform.forward);

            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, GameLayers.InteractableMask | GameLayers.EnvironmentMask, QueryTriggerInteraction.Collide))
            {
                if (hit.collider.gameObject.layer == GameLayers.Environment)
                {
                    return false;
                }

                if (Physics.Linecast(originTransform.position, hit.point, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
                {
                    return false;
                }

                IInteractable candidate = hit.collider.GetComponentInParent<IInteractable>();
                if (candidate != null && candidate.CanInteract(gameObject))
                {
                    interactable = candidate;
                    return true;
                }
            }

            return false;
        }
    }
}
