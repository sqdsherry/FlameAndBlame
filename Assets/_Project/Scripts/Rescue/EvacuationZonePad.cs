using FlameAndBlame.Player;
using FlameAndBlame.Props;
using UnityEngine;

namespace FlameAndBlame.Rescue
{
    public class EvacuationZonePad : MonoBehaviour, ITriggerRelayTarget
    {
        private static readonly Vector3[] SlotOffsets =
        {
            new Vector3(-1.0f, 0.04f, -0.9f),
            new Vector3(0.0f, 0.04f, -0.9f),
            new Vector3(1.0f, 0.04f, -0.9f),
            new Vector3(-1.0f, 0.04f, 0.9f),
            new Vector3(0.0f, 0.04f, 0.9f),
            new Vector3(1.0f, 0.04f, 0.9f)
        };

        private int _nextSlotIndex;

        public void OnRelayedTriggerEnter(Collider other)
        {
            HandleCollider(other);
        }

        public void OnRelayedTriggerStay(Collider other)
        {
            HandleCollider(other);
        }

        public void OnRelayedTriggerExit(Collider other)
        {
        }

        private void HandleCollider(Collider other)
        {
            if (other == null)
            {
                return;
            }

            RescueTarget directTarget = other.GetComponentInParent<RescueTarget>();
            if (directTarget != null && !directTarget.IsRescued && !directTarget.IsCarried)
            {
                directTarget.MarkRescued(GetNextPadPosition());
                return;
            }

            PlayerInteractionController carrier = other.GetComponentInParent<PlayerInteractionController>();
            if (carrier != null && carrier.HasCarriedTarget)
            {
                RescueTarget carried = carrier.DetachCarriedTargetForRescue();
                if (carried != null && !carried.IsRescued)
                {
                    carried.MarkRescued(GetNextPadPosition());
                }
            }
        }

        private Vector3 GetNextPadPosition()
        {
            Vector3 offset = SlotOffsets[_nextSlotIndex % SlotOffsets.Length];
            _nextSlotIndex++;
            return transform.position + offset;
        }
    }
}
