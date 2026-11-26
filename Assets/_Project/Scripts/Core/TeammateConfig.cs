using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "TeammateConfig", menuName = "FlameAndBlame/Configs/Teammate Config")]
    public class TeammateConfig : ScriptableObject
    {
        public float moveSpeed = 4.2f;
        public float stoppingDistance = 2.2f;
        public float minTumbleDuration = 1.2f;
        public float maxTumbleDuration = 3.5f;
        public float settleSpeed = 0.6f;
        public float recoverDuration = 0.45f;
        public float propKnockbackVelocityThreshold = 3.2f;
    }
}
