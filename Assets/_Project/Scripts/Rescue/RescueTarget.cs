using FlameAndBlame.Core;
using FlameAndBlame.Player;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Rescue
{
    public class RescueTarget : MonoBehaviour, IInteractable, IWaterInteractable, IKnockbackReceiver, IRescueTarget
    {
        public enum RescueState
        {
            Waiting,
            RagdollTumbling,
            Carried,
            Rescued
        }

        [SerializeField] private RescueTargetKind kind = RescueTargetKind.Child;
        [SerializeField] private string displayName = "Timmy";
        [SerializeField] private Transform visualRoot;
        [SerializeField] private PhysicsRagdollRig ragdollRig;
        [SerializeField] private RescueTargetHighlighter highlighter;
        [SerializeField] private float groundCheckDistance = 1.35f;

        private IRescueRegistry _rescueRegistry;
        private RescueConfig _config;
        private SignalBus _signalBus;
        private IBlameTrackerService _blameService;
        private AxeConfig _axeConfig;
        private Collider _rootCollider;

        private float _idlePhase;
        private float _canInteractAtTime;
        private float _lastHitSignalTime = -10f;
        private float _lastContinuousImpulseTime = -10f;
        private float _lastStyleBonusTime = -10f;
        private float _settledTimer;

        public RescueState State { get; private set; } = RescueState.Waiting;
        public RescueTargetKind Kind => kind;
        public string DisplayName => displayName;
        public float MassKg => _config != null ? _config.GetMass(kind) : GetFallbackMass(kind);
        public bool IsRescued => State == RescueState.Rescued;
        public bool IsCarried => State == RescueState.Carried;
        public float HighlightWeight { get; private set; }
        public PhysicsRagdollRig RagdollRig => ragdollRig;

        public Vector3 CenterPosition
        {
            get
            {
                if (State == RescueState.RagdollTumbling && ragdollRig != null)
                {
                    return ragdollRig.TorsoWorldPosition;
                }

                if (_rootCollider != null && _rootCollider.enabled)
                {
                    return _rootCollider.bounds.center;
                }

                return transform.position + Vector3.up * 0.45f;
            }
        }

        public Bounds HighlightBounds => highlighter != null
            ? highlighter.ComputeWorldBounds()
            : new Bounds(CenterPosition, Vector3.one * 0.8f);

        public string PromptText => $"Press [E] to Carry {displayName} ({MassKg:0.#} kg)";

        [Inject]
        public void Construct(
            IRescueRegistry rescueRegistry,
            RescueConfig config,
            SignalBus signalBus,
            [InjectOptional] IBlameTrackerService blameService = null,
            [InjectOptional] AxeConfig axeConfig = null)
        {
            _rescueRegistry = rescueRegistry;
            _config = config;
            _signalBus = signalBus;
            _blameService = blameService;
            _axeConfig = axeConfig;
        }

        private void Awake()
        {
            _rootCollider = GetComponent<Collider>();
            if (ragdollRig == null)
            {
                ragdollRig = GetComponent<PhysicsRagdollRig>();
            }
            if (highlighter == null)
            {
                highlighter = GetComponent<RescueTargetHighlighter>();
            }

            _idlePhase = Random.Range(0f, 10f);
            ragdollRig?.InitializeRigIfNeeded();
            SetHighlightWeight(0f);
        }

        private void Start()
        {
            _rescueRegistry?.Register(this);
        }

        private void OnDestroy()
        {
            _rescueRegistry?.Unregister(this);
        }

        public bool CanInteract(GameObject interactor)
        {
            return (State == RescueState.Waiting || State == RescueState.RagdollTumbling) && Time.time >= _canInteractAtTime;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor) || interactor == null)
            {
                return;
            }

            PlayerInteractionController controller = interactor.GetComponentInParent<PlayerInteractionController>();
            if (controller != null)
            {
                controller.TryPickupRescueTarget(this);
            }
        }

        public void SetHighlightWeight(float weight01)
        {
            HighlightWeight = Mathf.Clamp01(weight01);
            if (highlighter != null)
            {
                Color color = _config != null ? _config.highlightColor : new Color(0.24f, 0.96f, 0.78f, 1f);
                float intensity = _config != null ? _config.highlightEmissionIntensity : 1.8f;
                highlighter.SetHighlight(HighlightWeight, color, intensity);
            }
        }

        public void OnWaterHit(in WaterHitInfo hitInfo)
        {
            if (State == RescueState.Carried || State == RescueState.Rescued)
            {
                return;
            }

            if (State == RescueState.Waiting)
            {
                Vector3 initialVel = (hitInfo.Direction + Vector3.up * 0.42f).normalized * 4.5f;
                EnterRagdollTumbling(initialVel);
            }

            FireHitSignal();
        }

        public void ApplyImpulse(Vector3 impulse, Vector3 worldHitPoint, GameObject source = null)
        {
            if (State == RescueState.Carried || State == RescueState.Rescued)
            {
                return;
            }

            if (!IsFiniteVector(impulse))
            {
                return;
            }

            if (State == RescueState.Waiting)
            {
                EnterRagdollTumbling(Vector3.zero);
            }

            Vector3 finalImpulse = impulse;
            if (source != null && Time.time - _lastContinuousImpulseTime < 0.08f)
            {
                // Dampen rapid 50Hz continuous stream hits proportionally for light targets.
                finalImpulse *= Mathf.Clamp(MassKg / 22f, 0.28f, 0.85f);
            }
            _lastContinuousImpulseTime = Time.time;

            if (ragdollRig != null)
            {
                ragdollRig.ApplyRagdollImpulse(finalImpulse, worldHitPoint);
            }

            FireHitSignal();
        }

        public void LaunchFromTrampoline(Vector3 launchVelocity)
        {
            if (State == RescueState.Carried || State == RescueState.Rescued || !IsFiniteVector(launchVelocity))
            {
                return;
            }

            if (State == RescueState.Waiting || (ragdollRig != null && !ragdollRig.IsRagdollActive))
            {
                EnterRagdollTumbling(launchVelocity);
            }
            else if (ragdollRig != null)
            {
                var parts = ragdollRig.Parts;
                if (parts != null)
                {
                    for (int i = 0; i < parts.Length; i++)
                    {
                        Rigidbody rb = parts[i].body;
                        if (rb != null && !rb.isKinematic)
                        {
                            Vector3 vel = rb.linearVelocity;
                            if (vel.y < 0f)
                            {
                                vel.y = 0f;
                            }
                            vel += launchVelocity;
                            rb.linearVelocity = Vector3.ClampMagnitude(vel, 22f);
                        }
                    }
                }
            }

            FireHitSignal();
        }

        public void Carry(Transform carryPivot)
        {
            if (carryPivot == null || State == RescueState.Rescued)
            {
                return;
            }

            State = RescueState.Carried;
            _settledTimer = 0f;
            SetHighlightWeight(0f);

            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.zero;
                visualRoot.localRotation = Quaternion.identity;
            }

            if (ragdollRig != null)
            {
                ragdollRig.SetRagdollActive(false, Vector3.zero);
                ragdollRig.SetRootColliderEnabled(false);
            }
            else if (_rootCollider != null)
            {
                _rootCollider.enabled = false;
            }

            SetHierarchyLayer(GameLayers.WaterIgnore);
            transform.SetParent(carryPivot, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        public void Throw(Vector3 throwVelocity, Transform cameraTransform)
        {
            if (State == RescueState.Rescued)
            {
                return;
            }

            transform.SetParent(null, true);

            if (cameraTransform != null &&
                Physics.Linecast(cameraTransform.position, transform.position, out RaycastHit wallHit, GameLayers.EnvironmentMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 delta = transform.position - cameraTransform.position;
                Vector3 dir = delta.sqrMagnitude > 0.0001f ? delta.normalized : cameraTransform.forward;
                transform.position = wallHit.point - dir * 0.35f;
            }

            _canInteractAtTime = Time.time + 0.16f;
            SetHierarchyLayer(GameLayers.InteractableProp);
            EnterRagdollTumbling(throwVelocity);
            FireHitSignal();
        }

        public void MarkRescued(Vector3 padPos)
        {
            if (State == RescueState.Rescued)
            {
                return;
            }

            transform.SetParent(null, true);
            State = RescueState.Rescued;
            _settledTimer = 0f;
            SetHighlightWeight(0f);

            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.zero;
                visualRoot.localRotation = Quaternion.identity;
            }

            if (ragdollRig != null)
            {
                ragdollRig.SetRagdollActive(false, Vector3.zero);
                ragdollRig.SetRootColliderEnabled(false);
            }
            else if (_rootCollider != null)
            {
                _rootCollider.enabled = false;
            }

            SetHierarchyLayer(GameLayers.WaterIgnore);
            transform.position = padPos;
            transform.rotation = Quaternion.Euler(0f, Random.Range(-28f, 28f), 0f);

            _rescueRegistry?.NotifyRescued(this);
        }

        public void ConfigureEditor(
            RescueTargetKind targetKind,
            string targetName,
            Transform visual,
            PhysicsRagdollRig rig,
            RescueTargetHighlighter targetHighlighter)
        {
            kind = targetKind;
            displayName = targetName;
            visualRoot = visual;
            ragdollRig = rig;
            highlighter = targetHighlighter;
        }

        private void Update()
        {
            if (State == RescueState.Waiting)
            {
                if (visualRoot != null)
                {
                    float sway = Mathf.Sin(Time.time * 3.8f + _idlePhase) * 2.8f;
                    visualRoot.localRotation = Quaternion.Euler(0f, 0f, sway);
                }

                if (Time.timeSinceLevelLoad > 0.25f && GetStandingSupport() == null)
                {
                    EnterRagdollTumbling(Vector3.down * 1.5f);
                }
            }
        }

        internal Collider GetStandingSupport()
        {
            return Physics.Raycast(
                transform.position + Vector3.up * 0.4f,
                Vector3.down,
                out RaycastHit hit,
                groundCheckDistance,
                GameLayers.EnvironmentMask,
                QueryTriggerInteraction.Ignore) ? hit.collider : null;
        }

        private void FixedUpdate()
        {
            if (State != RescueState.RagdollTumbling || ragdollRig == null)
            {
                return;
            }

            ragdollRig.ClampAllPartVelocities();

            Vector3 torsoPos = ragdollRig.TorsoWorldPosition;
            if (!IsFiniteVector(torsoPos) || GameLayers.IsOutOfPlayableBounds(torsoPos))
            {
                ragdollRig.SetRagdollActive(false, Vector3.zero);
                transform.position = new Vector3(0f, 1.2f, -9.0f);
                EnterRagdollTumbling(Vector3.zero);
                return;
            }

            bool hasSupport = Physics.Raycast(
                torsoPos,
                Vector3.down,
                1.05f,
                GameLayers.EnvironmentMask,
                QueryTriggerInteraction.Ignore);

            if (hasSupport && ragdollRig.TorsoVelocity.magnitude < 0.35f)
            {
                _settledTimer += Time.fixedDeltaTime;
            }
            else
            {
                _settledTimer = 0f;
            }
        }

        public void ApplyAxeBonk(Vector3 impulse, Vector3 hitPoint)
        {
            if (IsRescued || IsCarried)
            {
                return;
            }

            ApplyImpulse(impulse, hitPoint, gameObject);
            int bonkCost = _axeConfig != null ? _axeConfig.axeBonkBlameDollars : 450;
            _blameService?.RecordIncident(
                BlameCategory.RescueChaos,
                $"Bonked {displayName} with Fire Axe",
                bonkCost,
                hitPoint);
        }

        public void RecordStyleBonus(Vector3 worldPos)
        {
            if (Time.time - _lastStyleBonusTime < 2.5f)
            {
                return;
            }

            _lastStyleBonusTime = Time.time;
            _blameService?.RecordIncident(
                BlameCategory.StyleBonus,
                $"Launched {displayName} for Style!",
                0,
                worldPos);
        }

        private void EnterRagdollTumbling(Vector3 inheritVelocity)
        {
            State = RescueState.RagdollTumbling;
            _settledTimer = 0f;

            if (visualRoot != null)
            {
                visualRoot.localPosition = Vector3.zero;
                visualRoot.localRotation = Quaternion.identity;
            }

            ragdollRig?.SetRagdollActive(true, inheritVelocity);
        }

        private void FireHitSignal()
        {
            if (Time.time - _lastHitSignalTime < 0.45f)
            {
                return;
            }

            _lastHitSignalTime = Time.time;
            _signalBus?.Fire(new RescueHitSignal(kind, CenterPosition));
        }

        private void SetHierarchyLayer(int layer)
        {
            SetLayerRecursiveSkippingOutlines(transform, layer);
        }

        private static void SetLayerRecursiveSkippingOutlines(Transform node, int layer)
        {
            if (node == null)
            {
                return;
            }

            if (node.name.StartsWith("OutlineShell"))
            {
                node.gameObject.layer = GameLayers.WaterIgnore;
                return;
            }

            node.gameObject.layer = layer;
            for (int i = 0; i < node.childCount; i++)
            {
                SetLayerRecursiveSkippingOutlines(node.GetChild(i), layer);
            }
        }

        private static float GetFallbackMass(RescueTargetKind targetKind)
        {
            switch (targetKind)
            {
                case RescueTargetKind.Cat: return 4.5f;
                case RescueTargetKind.Child: return 18f;
                case RescueTargetKind.Adult: return 42f;
                default: return 18f;
            }
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        }
    }
}
