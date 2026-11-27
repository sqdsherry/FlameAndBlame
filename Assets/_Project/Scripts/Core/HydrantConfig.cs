using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "HydrantConfig", menuName = "FlameAndBlame/Configs/Hydrant Config")]
    public class HydrantConfig : ScriptableObject
    {
        public float waterRange = 16f;
        public float waterRadius = 0.28f;
        public float fireHitRadius = 0.55f;
        public float extinguishPowerPerSec = 0.55f;
        public float propPushForce = 26f;
        public float teammateImpulse = 14f;
        public float playerRecoilAccel = 18.5f;
        public float airRecoilMultiplier = 2.4f;
        public float maxUpwardRecoilSpeed = 13.5f;
        public float pressureBuildSpeed = 0.18f;
        public float pressureCoolSpeed = 0.35f;
        public float overpressureBurstThreshold = 1.0f;
        public float rogueHoseDuration = 4.5f;
        public float rogueThrustForce = 24f;
        public float rogueTorqueStrength = 18f;
    }
}
