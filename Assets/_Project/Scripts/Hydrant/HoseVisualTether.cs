using UnityEngine;

namespace FlameAndBlame.Hydrant
{
    public class HoseVisualTether : MonoBehaviour
    {
        [SerializeField] private Transform wallHydrantAnchor;
        [SerializeField] private Transform nozzleBackAnchor;
        [SerializeField] private LineRenderer tetherLine;
        [SerializeField] private int segments = 20;
        [SerializeField] private float sagAmount = 0.85f;
        [SerializeField] private float maxSag = 2.8f;

        private Vector3[] _points;

        private void Awake()
        {
            if (segments < 3)
            {
                segments = 3;
            }
            _points = new Vector3[segments];
            if (tetherLine != null)
            {
                tetherLine.useWorldSpace = true;
                tetherLine.positionCount = segments;
            }
        }

        public void Configure(Transform wallAnchor, Transform nozzleAnchor, LineRenderer line)
        {
            wallHydrantAnchor = wallAnchor;
            nozzleBackAnchor = nozzleAnchor;
            tetherLine = line;
            if (segments < 3)
            {
                segments = 3;
            }
            _points = new Vector3[segments];
            if (tetherLine != null)
            {
                tetherLine.useWorldSpace = true;
                tetherLine.positionCount = segments;
            }
        }

        private void LateUpdate()
        {
            if (tetherLine == null || wallHydrantAnchor == null || nozzleBackAnchor == null)
            {
                return;
            }

            Vector3 start = wallHydrantAnchor.position;
            Vector3 end = nozzleBackAnchor.position;
            Vector3 mid = (start + end) * 0.5f;
            float distance = Vector3.Distance(start, end);
            mid.y -= Mathf.Min(sagAmount + distance * 0.08f, maxSag);
            mid.y = Mathf.Max(0.08f, mid.y);

            for (int i = 0; i < segments; i++)
            {
                float t = i / (float)(segments - 1);
                float inv = 1f - t;
                _points[i] = inv * inv * start + 2f * inv * t * mid + t * t * end;
            }

            tetherLine.SetPositions(_points);
        }
    }
}
