using UnityEngine;

namespace FlameAndBlame.Props
{
    public interface ITriggerRelayTarget
    {
        void OnRelayedTriggerEnter(Collider other);
        void OnRelayedTriggerStay(Collider other);
        void OnRelayedTriggerExit(Collider other);
    }

    public class TriggerZoneRelay : MonoBehaviour
    {
        private ITriggerRelayTarget _target;

        private void Awake()
        {
            _target = GetComponentInParent<ITriggerRelayTarget>();
        }

        private void OnTriggerEnter(Collider other)
        {
            _target?.OnRelayedTriggerEnter(other);
        }

        private void OnTriggerStay(Collider other)
        {
            _target?.OnRelayedTriggerStay(other);
        }

        private void OnTriggerExit(Collider other)
        {
            _target?.OnRelayedTriggerExit(other);
        }
    }
}
