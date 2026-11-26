using FlameAndBlame.Core;
using FlameAndBlame.Player;
using UnityEngine;

namespace FlameAndBlame.Props
{
    public class ClimbableLadder : MonoBehaviour, IWaterInteractable, ITriggerRelayTarget
    {
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Vector3 exitNormalLocal = Vector3.back;

        private Vector3 _baseVisualLocalPos;
        private float _shakeTimer;

        public Vector3 ExitNormal
        {
            get
            {
                Vector3 world = transform.TransformDirection(exitNormalLocal);
                world.y = 0f;
                return world.sqrMagnitude > 0.001f ? world.normalized : -transform.forward;
            }
        }

        private void Awake()
        {
            if (visualRoot != null)
            {
                _baseVisualLocalPos = visualRoot.localPosition;
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            _shakeTimer = 0.16f;
        }

        private void Update()
        {
            if (visualRoot == null || _shakeTimer <= 0f)
            {
                return;
            }

            _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.deltaTime);
            if (_shakeTimer > 0f)
            {
                float amp = 0.025f * (_shakeTimer / 0.16f);
                visualRoot.localPosition = _baseVisualLocalPos + new Vector3(
                    Mathf.Sin(Time.time * 55f) * amp,
                    0f,
                    Mathf.Cos(Time.time * 48f) * amp * 0.5f);
            }
            else
            {
                visualRoot.localPosition = _baseVisualLocalPos;
            }
        }

        public void OnRelayedTriggerEnter(Collider other)
        {
            FirstPersonMotor motor = other.GetComponentInParent<FirstPersonMotor>();
            if (motor != null)
            {
                motor.EnterLadder(this);
            }
        }

        public void OnRelayedTriggerStay(Collider other)
        {
        }

        public void OnRelayedTriggerExit(Collider other)
        {
            FirstPersonMotor motor = other.GetComponentInParent<FirstPersonMotor>();
            if (motor != null)
            {
                motor.ExitLadder(this);
            }
        }
    }
}
