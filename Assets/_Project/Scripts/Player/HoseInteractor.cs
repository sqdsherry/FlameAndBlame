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

        private IInputReader _inputReader;
        private HydrantNozzle _heldNozzle;

        public HydrantNozzle HeldNozzle => _heldNozzle;

        [Inject]
        public void Construct(IInputReader inputReader)
        {
            _inputReader = inputReader;
        }

        private void Start()
        {
            if (_inputReader != null)
            {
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
                _inputReader.OnDropHosePressed -= HandleDropHose;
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

            PlayerToolSwitcher switcher = GetComponent<PlayerToolSwitcher>();
            if (switcher != null && switcher.ActiveSlot != 0)
            {
                switcher.EquipSlot(0);
            }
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
    }
}
