using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Hydrant
{
    public class WaterStreamEmitter : MonoBehaviour
    {
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private LineRenderer streamLine;
        [SerializeField] private ParticleSystem nozzleParticles;
        [SerializeField] private ParticleSystem splashParticles;

        private const int StreamSegments = 12;
        private readonly RaycastHit[] _fireHits = new RaycastHit[16];
        private readonly Vector3[] _linePositions = new Vector3[StreamSegments];

        private HydrantConfig _config;
        private SignalBus _signalBus;

        private bool _isSpraying;
        private float _pressure01;
        private Transform _aimCamera;
        private GameObject _ignoredOwner;
        private bool _wasSprayingLastTick;
        private float _lastBroadcastPressure = -1f;
        private Vector3 _lastHitPoint;
        private bool _lastHasHit;

        [Inject]
        public void Construct(HydrantConfig config, SignalBus signalBus)
        {
            _config = config;
            _signalBus = signalBus;
        }

        private void Awake()
        {
            if (streamLine != null)
            {
                streamLine.positionCount = StreamSegments;
                streamLine.useWorldSpace = true;
                streamLine.enabled = false;
            }
        }

        public void SetSprayState(bool isSpraying, float pressure01, Transform aimCamera, GameObject ignoredOwner)
        {
            _isSpraying = isSpraying;
            _pressure01 = Mathf.Clamp01(pressure01);
            _aimCamera = aimCamera;
            _ignoredOwner = ignoredOwner;

            if (!isSpraying)
            {
                StopVisuals();
                bool pressureChanged = Mathf.Abs(_pressure01 - _lastBroadcastPressure) > 0.005f
                                       || (_pressure01 <= 0f && _lastBroadcastPressure > 0f);
                if (_wasSprayingLastTick || pressureChanged)
                {
                    _wasSprayingLastTick = false;
                    _lastBroadcastPressure = _pressure01;
                    Vector3 muzzlePos = muzzlePoint != null ? muzzlePoint.position : transform.position;
                    _signalBus?.Fire(new WaterSprayTickSignal(false, _pressure01, muzzlePos, muzzlePos, false));
                }
            }
        }

        private void FixedUpdate()
        {
            if (!_isSpraying || _config == null || muzzlePoint == null)
            {
                return;
            }

            Vector3 origin = muzzlePoint.position;
            Vector3 dir = ResolveAimDirection(origin);

            // Pass 1: Solid world, props, teammate
            bool hasSolidHit = Physics.SphereCast(
                origin,
                _config.waterRadius,
                dir,
                out RaycastHit solidHit,
                _config.waterRange,
                GameLayers.SolidWaterMask,
                QueryTriggerInteraction.Ignore);

            float maxDistance = hasSolidHit ? solidHit.distance : _config.waterRange;
            Vector3 endPoint = hasSolidHit ? solidHit.point : origin + dir * maxDistance;

            if (hasSolidHit)
            {
                ApplySolidHit(solidHit, dir);
            }

            // Pass 2: Fire triggers up to hit distance
            int fireCount = Physics.SphereCastNonAlloc(
                origin,
                _config.fireHitRadius,
                dir,
                _fireHits,
                maxDistance + 0.35f,
                GameLayers.FireMask,
                QueryTriggerInteraction.Collide);

            float dt = Time.fixedDeltaTime;
            for (int i = 0; i < fireCount; i++)
            {
                RaycastHit fh = _fireHits[i];
                if (fh.collider == null)
                {
                    continue;
                }

                IWaterInteractable target = fh.collider.GetComponentInParent<IWaterInteractable>();
                if (target == null)
                {
                    continue;
                }

                Vector3 hitPoint = fh.point == Vector3.zero ? fh.collider.bounds.center : fh.point;
                Vector3 hitNormal = fh.normal == Vector3.zero ? -dir : fh.normal;
                WaterHitInfo hitInfo = new WaterHitInfo(
                    hitPoint,
                    hitNormal,
                    dir,
                    _config.extinguishPowerPerSec,
                    _config.propPushForce,
                    dt,
                    gameObject);
                target.OnWaterHit(in hitInfo);
            }

            _lastHitPoint = endPoint;
            _lastHasHit = hasSolidHit;
            _wasSprayingLastTick = true;
            _lastBroadcastPressure = _pressure01;

            _signalBus?.Fire(new WaterSprayTickSignal(true, _pressure01, origin, endPoint, hasSolidHit));
        }

        private void LateUpdate()
        {
            if (!_isSpraying || muzzlePoint == null)
            {
                return;
            }

            UpdateVisuals(muzzlePoint.position, _lastHitPoint, _lastHasHit);
        }

        private Vector3 ResolveAimDirection(Vector3 muzzleOrigin)
        {
            if (_aimCamera == null)
            {
                return muzzlePoint.forward;
            }

            Ray camRay = new Ray(_aimCamera.position, _aimCamera.forward);
            Vector3 targetPoint = _aimCamera.position + _aimCamera.forward * _config.waterRange;
            if (Physics.Raycast(camRay, out RaycastHit aimHit, _config.waterRange, GameLayers.SolidWaterMask, QueryTriggerInteraction.Ignore))
            {
                if (aimHit.distance > 1.2f)
                {
                    targetPoint = aimHit.point;
                }
            }

            Vector3 dir = targetPoint - muzzleOrigin;
            return dir.sqrMagnitude > 0.01f ? dir.normalized : _aimCamera.forward;
        }

        private void ApplySolidHit(RaycastHit hit, Vector3 dir)
        {
            if (hit.collider == null)
            {
                return;
            }

            if (_ignoredOwner != null &&
                (hit.collider.gameObject == _ignoredOwner || hit.collider.transform.IsChildOf(_ignoredOwner.transform)))
            {
                return;
            }

            Rigidbody rb = hit.rigidbody;
            if (rb != null && !rb.isKinematic)
            {
                // Strong continuous force scaled so chairs and desks slide/tumble noticeably.
                rb.AddForceAtPosition(dir * (_config.propPushForce * 16f), hit.point, ForceMode.Force);
            }

            IWaterInteractable waterInteractable = hit.collider.GetComponentInParent<IWaterInteractable>();
            if (waterInteractable != null)
            {
                WaterHitInfo info = new WaterHitInfo(
                    hit.point,
                    hit.normal,
                    dir,
                    _config.extinguishPowerPerSec,
                    _config.propPushForce,
                    Time.fixedDeltaTime,
                    gameObject);
                waterInteractable.OnWaterHit(in info);
            }

            IKnockbackReceiver knockback = hit.collider.GetComponentInParent<IKnockbackReceiver>();
            if (knockback != null)
            {
                Vector3 impulse = (dir + Vector3.up * 0.35f).normalized * _config.teammateImpulse;
                knockback.ApplyImpulse(impulse, hit.point, gameObject);
            }
        }

        private void UpdateVisuals(Vector3 origin, Vector3 endPoint, bool hasHit)
        {
            if (streamLine != null)
            {
                streamLine.enabled = true;
                Vector3 span = endPoint - origin;
                Vector3 forward = span.sqrMagnitude > 0.001f ? span.normalized : muzzlePoint.forward;
                Vector3 side = Vector3.Cross(forward, Vector3.up);
                if (side.sqrMagnitude < 0.001f)
                {
                    side = Vector3.Cross(forward, Vector3.right);
                }
                side.Normalize();
                Vector3 up = Vector3.Cross(side, forward).normalized;

                float time = Time.time * 28f;
                float waveAmp = 0.04f + _pressure01 * 0.05f;

                for (int i = 0; i < StreamSegments; i++)
                {
                    float t = i / (float)(StreamSegments - 1);
                    Vector3 p = Vector3.Lerp(origin, endPoint, t);
                    float envelope = Mathf.Sin(t * Mathf.PI);
                    float waveX = Mathf.Sin(time + t * 9f) * waveAmp * envelope;
                    float waveY = Mathf.Cos(time * 0.8f + t * 7f) * waveAmp * 0.6f * envelope;
                    p += side * waveX + up * waveY;
                    p.y -= t * t * 0.12f;
                    _linePositions[i] = p;
                }

                streamLine.SetPositions(_linePositions);
                float width = Mathf.Lerp(0.11f, 0.18f, _pressure01);
                streamLine.startWidth = width;
                streamLine.endWidth = width * 1.45f;
            }

            if (nozzleParticles != null && !nozzleParticles.isPlaying)
            {
                nozzleParticles.Play();
            }

            if (splashParticles != null)
            {
                splashParticles.transform.position = endPoint;
                if (hasHit)
                {
                    if (!splashParticles.isPlaying)
                    {
                        splashParticles.Play();
                    }
                }
                else if (splashParticles.isPlaying)
                {
                    splashParticles.Stop();
                }
            }
        }

        private void StopVisuals()
        {
            if (streamLine != null && streamLine.enabled)
            {
                streamLine.enabled = false;
            }

            if (nozzleParticles != null && nozzleParticles.isPlaying)
            {
                nozzleParticles.Stop();
            }

            if (splashParticles != null && splashParticles.isPlaying)
            {
                splashParticles.Stop();
            }
        }
    }
}
