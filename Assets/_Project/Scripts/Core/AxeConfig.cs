using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "AxeConfig", menuName = "FlameAndBlame/Configs/Axe Config")]
    public class AxeConfig : ScriptableObject
    {
        public float chopRange = 2.6f;
        public float chopRadius = 0.35f;
        public float chopCooldown = 0.42f;
        public float chopBarricadeDamage = 55f;
        public float propHitImpulse = 16f;
        public float rescueBonkImpulse = 12f;
        public int barricadeBlameDollars = 180;
        public int axeBonkBlameDollars = 450;
    }
}
