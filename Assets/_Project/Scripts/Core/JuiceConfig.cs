using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "JuiceConfig", menuName = "FlameAndBlame/Configs/Juice Config")]
    public class JuiceConfig : ScriptableObject
    {
        public float recoilShakeIntensity = 0.08f;
        public float slamShakeIntensity = 0.45f;
        public float explosionShakeIntensity = 0.75f;
        public float baseFov = 72f;
        public float maxRecoilFovBoost = 14f;
    }
}
