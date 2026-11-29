using System;
using UnityEngine;

namespace FlameAndBlame.Core
{
    public class PhysicsRagdollRig : MonoBehaviour
    {
        [Serializable]
        public struct RagdollPart
        {
            public Transform partTransform;
            public Rigidbody body;
            public Collider collider;
            public CharacterJoint joint;
            [HideInInspector] public Vector3 bindLocalPos;
            [HideInInspector] public Quaternion bindLocalRot;
        }

        private const float MaxSafeSpeed = 22f;

        [SerializeField] private Rigidbody torsoBody;
        [SerializeField] private Collider rootCollider;
        [SerializeField] private RagdollPart[] parts = Array.Empty<RagdollPart>();

        private Vector3[] _recoverStartLocalPos;
        private Quaternion[] _recoverStartLocalRot;
        private Vector3[] _scratchWorldPos;
        private Quaternion[] _scratchWorldRot;
        private bool _hasRecoveryStartPose;
        private bool _initialized;

        public bool IsRagdollActive { get; private set; }
        public Rigidbody TorsoBody => torsoBody;
        public Collider RootCollider => rootCollider;
        public float TotalMass { get; private set; } = 1f;
        public Vector3 TorsoWorldPosition => torsoBody != null ? torsoBody.position : transform.position;
        public Vector3 TorsoVelocity => torsoBody != null ? torsoBody.linearVelocity : Vector3.zero;
        public RagdollPart[] Parts => parts;

        private void Awake()
        {
            InitializeRigIfNeeded();
        }

        public void InitializeRigIfNeeded()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;

            int count = parts != null ? parts.Length : 0;
            _recoverStartLocalPos = new Vector3[count];
            _recoverStartLocalRot = new Quaternion[count];
            _scratchWorldPos = new Vector3[count];
            _scratchWorldRot = new Quaternion[count];

            float massSum = 0f;

            for (int i = 0; i < count; i++)
            {
                RagdollPart part = parts[i];
                if (part.partTransform == null && part.body != null)
                {
                    part.partTransform = part.body.transform;
                }

                if (part.partTransform != null)
                {
                    part.bindLocalPos = part.partTransform.localPosition;
                    part.bindLocalRot = part.partTransform.localRotation;
                }

                if (part.joint != null)
                {
                    part.joint.enableProjection = true;
                    part.joint.projectionDistance = 0.05f;
                    part.joint.projectionAngle = 10f;
                    part.joint.enablePreprocessing = false;
                }

                if (part.body != null)
                {
                    part.body.solverIterations = 8;
                    part.body.maxDepenetrationVelocity = 8f;
                    part.body.angularDamping = 1.2f;
                    part.body.interpolation = RigidbodyInterpolation.Interpolate;
                    massSum += Mathf.Max(0.1f, part.body.mass);
                }

                parts[i] = part;
            }

            TotalMass = Mathf.Max(1f, massSum);

            // Prevent internal solver explosions by disabling collisions between all parts of this rig.
            for (int i = 0; i < count; i++)
            {
                Collider colA = parts[i].collider;
                if (colA == null)
                {
                    continue;
                }

                if (rootCollider != null && colA != rootCollider)
                {
                    Physics.IgnoreCollision(colA, rootCollider, true);
                }

                for (int j = i + 1; j < count; j++)
                {
                    Collider colB = parts[j].collider;
                    if (colB != null && colA != colB)
                    {
                        Physics.IgnoreCollision(colA, colB, true);
                    }
                }
            }

            SetRagdollActive(false, Vector3.zero);
        }

        public void SetRagdollActive(bool active, Vector3 inheritVelocity)
        {
            InitializeRigIfNeeded();
            IsRagdollActive = active;
            _hasRecoveryStartPose = false;

            int count = parts != null ? parts.Length : 0;

            if (active)
            {
                if (rootCollider != null)
                {
                    rootCollider.enabled = false;
                }

                Vector3 clampedVel = IsFinite(inheritVelocity)
                    ? Vector3.ClampMagnitude(inheritVelocity, MaxSafeSpeed)
                    : Vector3.zero;

                for (int i = 0; i < count; i++)
                {
                    RagdollPart part = parts[i];
                    if (part.collider != null)
                    {
                        part.collider.enabled = true;
                    }

                    if (part.body != null)
                    {
                        part.body.interpolation = RigidbodyInterpolation.Interpolate;
                        part.body.isKinematic = false;
                        part.body.useGravity = true;
                        part.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                        part.body.linearVelocity = clampedVel;
                        part.body.angularVelocity = Vector3.zero;
                    }
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    RagdollPart part = parts[i];
                    if (part.body != null)
                    {
                        part.body.interpolation = RigidbodyInterpolation.None;
                        part.body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                        if (!part.body.isKinematic)
                        {
                            part.body.linearVelocity = Vector3.zero;
                            part.body.angularVelocity = Vector3.zero;
                        }
                        part.body.isKinematic = true;
                        part.body.useGravity = false;
                    }

                    if (part.collider != null)
                    {
                        part.collider.enabled = false;
                    }

                    if (part.partTransform != null)
                    {
                        part.partTransform.localPosition = part.bindLocalPos;
                        part.partTransform.localRotation = part.bindLocalRot;
                    }
                }

                if (rootCollider != null)
                {
                    rootCollider.enabled = true;
                }
            }
        }

        public void SetRootColliderEnabled(bool enabled)
        {
            if (rootCollider != null)
            {
                rootCollider.enabled = enabled;
            }
        }

        public void PrepareRecoveryAtPosition(Vector3 targetRootPos, Quaternion targetRootRot)
        {
            InitializeRigIfNeeded();
            IsRagdollActive = false;

            int count = parts != null ? parts.Length : 0;

            for (int i = 0; i < count; i++)
            {
                RagdollPart part = parts[i];
                if (part.body != null)
                {
                    part.body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    if (!part.body.isKinematic)
                    {
                        part.body.linearVelocity = Vector3.zero;
                        part.body.angularVelocity = Vector3.zero;
                    }
                    part.body.isKinematic = true;
                    part.body.useGravity = false;
                }

                if (part.collider != null)
                {
                    part.collider.enabled = false;
                }

                if (part.partTransform != null)
                {
                    _scratchWorldPos[i] = part.partTransform.position;
                    _scratchWorldRot[i] = part.partTransform.rotation;
                }
            }

            transform.position = targetRootPos;
            transform.rotation = targetRootRot;

            for (int i = 0; i < count; i++)
            {
                Transform pt = parts[i].partTransform;
                if (pt == null)
                {
                    continue;
                }

                pt.SetPositionAndRotation(_scratchWorldPos[i], _scratchWorldRot[i]);
                _recoverStartLocalPos[i] = pt.localPosition;
                _recoverStartLocalRot[i] = pt.localRotation;
            }

            _hasRecoveryStartPose = true;
        }

        public void BlendPartsToBindPose(float t)
        {
            if (parts == null)
            {
                return;
            }

            float clampedT = Mathf.Clamp01(t);
            for (int i = 0; i < parts.Length; i++)
            {
                Transform pt = parts[i].partTransform;
                if (pt == null)
                {
                    continue;
                }

                if (_hasRecoveryStartPose)
                {
                    pt.localPosition = Vector3.Lerp(_recoverStartLocalPos[i], parts[i].bindLocalPos, clampedT);
                    pt.localRotation = Quaternion.Slerp(_recoverStartLocalRot[i], parts[i].bindLocalRot, clampedT);
                }
                else
                {
                    pt.localPosition = Vector3.Lerp(pt.localPosition, parts[i].bindLocalPos, clampedT);
                    pt.localRotation = Quaternion.Slerp(pt.localRotation, parts[i].bindLocalRot, clampedT);
                }
            }
        }

        public void ApplyRagdollImpulse(Vector3 impulse, Vector3 worldHitPoint)
        {
            if (!IsFinite(impulse))
            {
                return;
            }

            Vector3 clampedImpulse = Vector3.ClampMagnitude(impulse, 35f * Mathf.Max(1f, TotalMass));

            if (torsoBody != null && !torsoBody.isKinematic)
            {
                torsoBody.WakeUp();
                Vector3 torsoDeltaV = (clampedImpulse * 0.7f) / Mathf.Max(0.1f, torsoBody.mass);
                torsoBody.linearVelocity = Vector3.ClampMagnitude(torsoBody.linearVelocity + torsoDeltaV, MaxSafeSpeed);
                torsoBody.AddTorque(UnityEngine.Random.insideUnitSphere * (0.3f * torsoBody.mass), ForceMode.Impulse);
            }

            Rigidbody closestBody = torsoBody;
            float bestDistSq = float.MaxValue;
            if (parts != null)
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    Rigidbody rb = parts[i].body;
                    if (rb == null || rb.isKinematic)
                    {
                        continue;
                    }

                    float dSq = (rb.worldCenterOfMass - worldHitPoint).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        closestBody = rb;
                    }
                }
            }

            if (closestBody != null && !closestBody.isKinematic)
            {
                closestBody.WakeUp();
                closestBody.AddForceAtPosition(clampedImpulse * 0.3f, worldHitPoint, ForceMode.Impulse);
            }

            ClampAllPartVelocities();
        }

        public void ClampAllPartVelocities()
        {
            if (parts == null)
            {
                return;
            }

            for (int i = 0; i < parts.Length; i++)
            {
                Rigidbody rb = parts[i].body;
                if (rb == null || rb.isKinematic)
                {
                    continue;
                }

                Vector3 vel = rb.linearVelocity;
                if (!IsFinite(vel))
                {
                    rb.linearVelocity = Vector3.zero;
                }
                else if (vel.sqrMagnitude > MaxSafeSpeed * MaxSafeSpeed)
                {
                    rb.linearVelocity = vel.normalized * MaxSafeSpeed;
                }
            }
        }

        public void ConfigureParts(Rigidbody torso, Collider rootCol, RagdollPart[] ragdollParts)
        {
            torsoBody = torso;
            rootCollider = rootCol;
            parts = ragdollParts ?? Array.Empty<RagdollPart>();
            _initialized = false;
        }

        private static bool IsFinite(Vector3 v)
        {
            return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
        }
    }
}
