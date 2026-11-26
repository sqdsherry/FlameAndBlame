using FlameAndBlame.Core;
using FlameAndBlame.Hydrant;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Player
{
    public class HoseInteractor : MonoBehaviour
    {
        [SerializeField] private Transform holdPivot;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private HydrantNozzle initialNozzle;
        [SerializeField] private float interactDistance = 3.5f;

        private IInputReader _inputReader;
        private SignalBus _signalBus;
        private HydrantNozzle _heldNozzle;
        private string _lastPrompt = string.Empty;

        public HydrantNozzle HeldNozzle => _heldNozzle;

        [Inject]
        public void Construct(IInputReader inputReader, SignalBus signalBus)
        {
            _inputReader = inputReader;
            _signalBus = signalBus;
        }

        private void Start()
        {
            if (_inputReader != null)
            {
                _inputReader.OnInteractPressed += HandleInteract;
                _inputReader.OnDropHosePressed += HandleDropHose;
            }

            if (initialNozzle != null)
            {
                AttachNozzle(initialNozzle);
            }
        }

        private void OnDestroy()
        {
            if (_inputReader != null)
            {
                _inputReader.OnInteractPressed -= HandleInteract;
                _inputReader.OnDropHosePressed -= HandleDropHose;
            }
        }

        private void Update()
        {
            string prompt = string.Empty;
            if (TryFindInteractable(out IInteractable interactable))
            {
                prompt = interactable.PromptText;
            }

            if (prompt != _lastPrompt)
            {
                _lastPrompt = prompt;
                _signalBus?.Fire(new InteractionPromptSignal(prompt));
            }
        }

        public void AttachNozzle(HydrantNozzle nozzle)
        {
            if (nozzle == null || holdPivot == null)
            {
                return;
            }

            _heldNozzle = nozzle;
            nozzle.AttachToHolder(this, holdPivot, cameraTransform);
        }

        public void ForceDetachNozzle(Vector3 throwVelocity, bool keepSpraying)
        {
            if (_heldNozzle == null)
            {
                return;
            }

            HydrantNozzle nozzle = _heldNozzle;
            _heldNozzle = null;

            if (cameraTransform != null &&
                Physics.Linecast(cameraTransform.position, nozzle.transform.position, out RaycastHit wallHit, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 camToNozzle = nozzle.transform.position - cameraTransform.position;
                Vector3 dir = camToNozzle.sqrMagnitude > 0.0001f ? camToNozzle.normalized : cameraTransform.forward;
                nozzle.transform.position = wallHit.point - dir * 0.25f;
            }

            nozzle.DropFromHands(throwVelocity, keepSpraying);
        }

        private void HandleDropHose()
        {
            if (_heldNozzle == null)
            {
                return;
            }

            Transform cam = cameraTransform != null ? cameraTransform : transform;
            Vector3 velocity = cam.forward * 5f + Vector3.up * 2f;
            ForceDetachNozzle(velocity, keepSpraying: true);
        }

        private void HandleInteract()
        {
            if (TryFindInteractable(out IInteractable interactable))
            {
                interactable.Interact(gameObject);
            }
        }

        private bool TryFindInteractable(out IInteractable interactable)
        {
            interactable = null;
            Transform originTransform = cameraTransform != null ? cameraTransform : transform;
            Ray ray = new Ray(originTransform.position, originTransform.forward);

            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, GameLayers.InteractableMask, QueryTriggerInteraction.Collide))
            {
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
