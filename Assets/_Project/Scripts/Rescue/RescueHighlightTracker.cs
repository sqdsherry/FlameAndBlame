using FlameAndBlame.Core;
using FlameAndBlame.UI;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Rescue
{
    [RequireComponent(typeof(Camera))]
    public class RescueHighlightTracker : MonoBehaviour
    {
        private const int MaxTrackedTargets = 16;

        private Camera _camera;
        private IRescueRegistry _rescueRegistry;
        private RescueConfig _rescueConfig;
        private GameHudPresenter _hudPresenter;

        private readonly Plane[] _frustumPlanes = new Plane[6];
        private readonly float[] _weights = new float[MaxTrackedTargets];

        [Inject]
        public void Construct(
            IRescueRegistry rescueRegistry,
            RescueConfig rescueConfig,
            [InjectOptional] GameHudPresenter hudPresenter)
        {
            _rescueRegistry = rescueRegistry;
            _rescueConfig = rescueConfig;
            _hudPresenter = hudPresenter;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            if (_camera == null || _rescueRegistry == null || _rescueConfig == null)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(_camera, _frustumPlanes);
            _hudPresenter?.BeginRescueBracketFrame();

            var targets = _rescueRegistry.Targets;
            int count = Mathf.Min(targets.Count, MaxTrackedTargets);
            Vector3 camPos = _camera.transform.position;
            float maxDistSq = _rescueConfig.maxHighlightDistance * _rescueConfig.maxHighlightDistance;
            float fadeStep = _rescueConfig.highlightFadeSpeed * Time.deltaTime;

            for (int i = 0; i < count; i++)
            {
                IRescueTarget target = targets[i];
                if (target == null)
                {
                    continue;
                }

                bool visible = false;
                Bounds bounds = default;

                if (!target.IsRescued && !target.IsCarried)
                {
                    Vector3 center = target.CenterPosition;
                    if ((center - camPos).sqrMagnitude <= maxDistSq)
                    {
                        bounds = target.HighlightBounds;
                        if (GeometryUtility.TestPlanesAABB(_frustumPlanes, bounds))
                        {
                            bool occluded = Physics.Linecast(
                                camPos,
                                center,
                                GameLayers.EnvironmentMask,
                                QueryTriggerInteraction.Ignore);

                            if (!occluded)
                            {
                                visible = true;
                            }
                        }
                    }
                }

                float desired = visible ? 1f : 0f;
                _weights[i] = Mathf.MoveTowards(_weights[i], desired, fadeStep);
                target.SetHighlightWeight(_weights[i]);

                if (_hudPresenter != null && _weights[i] > 0.1f && !target.IsRescued && !target.IsCarried)
                {
                    if (!visible)
                    {
                        bounds = target.HighlightBounds;
                    }

                    if (TryProjectBoundsToScreen(bounds, out Vector2 minScreen, out Vector2 maxScreen))
                    {
                        _hudPresenter.PushRescueBracket(minScreen, maxScreen, target.DisplayName, target.MassKg, _weights[i]);
                    }
                }
            }

            _hudPresenter?.EndRescueBracketFrame();
        }

        private bool TryProjectBoundsToScreen(in Bounds bounds, out Vector2 minScreen, out Vector2 maxScreen)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;

            minScreen = new Vector2(float.MaxValue, float.MaxValue);
            maxScreen = new Vector2(float.MinValue, float.MinValue);
            bool anyInFront = false;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                        Vector3 sp = _camera.WorldToScreenPoint(corner);
                        if (sp.z > 0.05f)
                        {
                            anyInFront = true;
                            if (sp.x < minScreen.x) minScreen.x = sp.x;
                            if (sp.y < minScreen.y) minScreen.y = sp.y;
                            if (sp.x > maxScreen.x) maxScreen.x = sp.x;
                            if (sp.y > maxScreen.y) maxScreen.y = sp.y;
                        }
                    }
                }
            }

            return anyInFront && maxScreen.x > minScreen.x && maxScreen.y > minScreen.y;
        }
    }
}
