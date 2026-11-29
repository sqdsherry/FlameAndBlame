using System.Collections;
using FlameAndBlame.Core;
using FlameAndBlame.Player;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Hydrant
{
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public class HydrantNozzle : MonoBehaviour, IInteractable
    {
        public enum NozzleState
        {
            Held,
            DroppedRogue
        }

        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Transform hoseAttachAnchor;
        [SerializeField] private WaterStreamEmitter waterEmitter;
        [SerializeField] private RogueHoseThruster rogueThruster;

        private Rigidbody _rb;
        private Collider _collider;
        private MeshRenderer[] _cachedRenderers;
        private IInputReader _inputReader;
        private HydrantConfig _config;

        private HoseInteractor _holder;
        private Transform _aimCamera;
        private FirstPersonMotor _playerMotor;
        private IKnockbackReceiver _playerKnockback;
        private Coroutine _layerRestoreRoutine;
        private float _canGrabAtTime;

        public NozzleState State { get; private set; } = NozzleState.DroppedRogue;
        public float CurrentPressure { get; private set; }
        public bool IsStowed { get; private set; }
        public Transform MuzzlePoint => muzzlePoint;
        public Transform HoseAttachAnchor => hoseAttachAnchor != null ? hoseAttachAnchor : transform;

        public string PromptText => rogueThruster != null && rogueThruster.IsActive
            ? "Press [E] to Grab Wild Hose!"
            : "Press [E] to Grab Hose";

        [Inject]
        public void Construct(IInputReader inputReader, HydrantConfig config)
        {
            _inputReader = inputReader;
            _config = config;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _cachedRenderers = GetComponentsInChildren<MeshRenderer>(true);

            if (waterEmitter == null)
            {
                waterEmitter = GetComponent<WaterStreamEmitter>();
            }

            if (rogueThruster == null)
            {
                rogueThruster = GetComponent<RogueHoseThruster>();
            }
        }

        public bool CanInteract(GameObject interactor)
        {
            return State == NozzleState.DroppedRogue && Time.time >= _canGrabAtTime;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor))
            {
                return;
            }

            HoseInteractor hoseInteractor = interactor.GetComponent<HoseInteractor>();
            if (hoseInteractor != null)
            {
                hoseInteractor.AttachNozzle(this);
            }
        }

        public void AttachToHolder(HoseInteractor holder, Transform holdPivot, Transform aimCamera)
        {
            if (_layerRestoreRoutine != null)
            {
                StopCoroutine(_layerRestoreRoutine);
                _layerRestoreRoutine = null;
            }

            State = NozzleState.Held;
            IsStowed = false;
            SetVisualsVisible(true);
            _holder = holder;
            _aimCamera = aimCamera;
            _playerMotor = holder.GetComponentInParent<FirstPersonMotor>();
            _playerKnockback = holder.GetComponentInParent<IKnockbackReceiver>();

            if (rogueThruster != null)
            {
                rogueThruster.Deactivate();
            }

            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _rb.interpolation = RigidbodyInterpolation.None;
            _rb.isKinematic = true;
            _rb.useGravity = false;

            SetHierarchyLayer(GameLayers.WaterIgnore);
            _collider.isTrigger = true;

            transform.SetParent(holdPivot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            _rb.position = transform.position;
            _rb.rotation = transform.rotation;
        }

        private void LateUpdate()
        {
            if (State == NozzleState.Held && !IsStowed && transform.parent != null)
            {
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }
        }

        public void DropFromHands(Vector3 throwVelocity, bool keepSpraying)
        {
            IsStowed = false;
            SetVisualsVisible(true);
            State = NozzleState.DroppedRogue;
            _canGrabAtTime = Time.time + 0.2f;

            Transform previousOwner = _holder != null ? _holder.transform : null;
            _holder = null;
            _aimCamera = null;
            _playerMotor = null;
            _playerKnockback = null;

            transform.SetParent(null, true);
            SetHierarchyLayer(GameLayers.WaterIgnore);
            _collider.isTrigger = false;

            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.isKinematic = false;
            _rb.useGravity = true;
            _rb.linearVelocity = throwVelocity;
            _rb.angularVelocity = Random.insideUnitSphere * 8f;

            if (_layerRestoreRoutine != null)
            {
                StopCoroutine(_layerRestoreRoutine);
            }
            _layerRestoreRoutine = StartCoroutine(EnableInteractableLayerAfterDelay(0.15f));

            if (keepSpraying && rogueThruster != null && _config != null)
            {
                rogueThruster.Activate(_config.rogueHoseDuration);
            }
            else if (waterEmitter != null)
            {
                waterEmitter.SetSprayState(false, CurrentPressure, null, previousOwner != null ? previousOwner.gameObject : null);
            }
        }

        private void FixedUpdate()
        {
            if (_config == null || waterEmitter == null)
            {
                return;
            }

            if (State == NozzleState.Held)
            {
                if (IsStowed)
                {
                    CurrentPressure = Mathf.MoveTowards(CurrentPressure, 0f, _config.pressureCoolSpeed * Time.fixedDeltaTime);
                    GameObject stowedOwner = _holder != null ? _holder.gameObject : null;
                    waterEmitter.SetSprayState(false, CurrentPressure, _aimCamera, stowedOwner);
                    return;
                }

                bool spraying = _inputReader != null && _inputReader.IsAttackHeld;
                if (spraying)
                {
                    CurrentPressure = Mathf.MoveTowards(CurrentPressure, 1f, _config.pressureBuildSpeed * Time.fixedDeltaTime);
                    ApplyHeldRecoil();

                    if (CurrentPressure >= _config.overpressureBurstThreshold && _holder != null)
                    {
                        CurrentPressure = 0.65f;
                        Vector3 launchDir = _aimCamera != null ? _aimCamera.forward : transform.forward;
                        _holder.ForceDetachNozzle(launchDir * 4.5f + Vector3.up * 3.5f, keepSpraying: true);
                        return;
                    }
                }
                else
                {
                    CurrentPressure = Mathf.MoveTowards(CurrentPressure, 0f, _config.pressureCoolSpeed * Time.fixedDeltaTime);
                }

                GameObject ownerObj = _holder != null ? _holder.gameObject : null;
                waterEmitter.SetSprayState(spraying, CurrentPressure, _aimCamera, ownerObj);
            }
            else
            {
            if (State == NozzleState.DroppedRogue && _rb != null)
            {
                Vector3 pos = transform.position;
                if (!float.IsFinite(pos.x) || !float.IsFinite(pos.y) || !float.IsFinite(pos.z) ||
                    GameLayers.IsOutOfPlayableBounds(pos))
                {
                    _rb.position = new Vector3(-3.2f, 1.2f, -11.5f);
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
            }

                bool rogueSpraying = rogueThruster != null && rogueThruster.IsActive;
                if (!rogueSpraying)
                {
                    CurrentPressure = Mathf.MoveTowards(CurrentPressure, 0f, _config.pressureCoolSpeed * Time.fixedDeltaTime);
                }
                else
                {
                    CurrentPressure = 1f;
                }

                waterEmitter.SetSprayState(rogueSpraying, CurrentPressure, null, gameObject);
            }
        }

        public void SetStowed(bool stowed)
        {
            if (State != NozzleState.Held)
            {
                IsStowed = false;
                return;
            }

            IsStowed = stowed;
            SetVisualsVisible(!stowed);

            if (stowed && waterEmitter != null)
            {
                GameObject ownerObj = _holder != null ? _holder.gameObject : null;
                waterEmitter.SetSprayState(false, CurrentPressure, _aimCamera, ownerObj);
            }
        }

        private void SetVisualsVisible(bool visible)
        {
            if (_cachedRenderers == null)
            {
                _cachedRenderers = GetComponentsInChildren<MeshRenderer>(true);
            }

            for (int i = 0; i < _cachedRenderers.Length; i++)
            {
                if (_cachedRenderers[i] != null)
                {
                    _cachedRenderers[i].enabled = visible;
                }
            }
        }

        private void ApplyHeldRecoil()
        {
            if (_playerKnockback == null || muzzlePoint == null)
            {
                return;
            }

            bool isGrounded = _playerMotor != null && _playerMotor.IsGrounded;
            float mult = isGrounded ? 1f : _config.airRecoilMultiplier;
            Vector3 aimDir = _aimCamera != null ? _aimCamera.forward : muzzlePoint.forward;
            Vector3 impulse = -aimDir * (_config.playerRecoilAccel * mult * Time.fixedDeltaTime);

            _playerKnockback.ApplyImpulse(impulse, muzzlePoint.position, gameObject);
            if (_playerMotor != null)
            {
                _playerMotor.ClampUpwardExternalVelocity(_config.maxUpwardRecoilSpeed);
            }
        }

        private IEnumerator EnableInteractableLayerAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (State == NozzleState.DroppedRogue)
            {
                SetHierarchyLayer(GameLayers.InteractableProp);
            }
            _layerRestoreRoutine = null;
        }

        private void SetHierarchyLayer(int layer)
        {
            gameObject.layer = layer;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child.gameObject.layer != GameLayers.Fire)
                {
                    child.gameObject.layer = layer;
                }
            }
        }
    }
}
