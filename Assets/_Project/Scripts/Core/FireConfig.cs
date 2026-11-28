using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "FireConfig", menuName = "FlameAndBlame/Configs/Fire Config")]
    public class FireConfig : ScriptableObject
    {
        public float defaultExtinguishHealth = 1.0f;
        public float regrowDelay = 1.8f;
        public float regrowRate = 0.16f;
        public float spreadRadius = 3.2f;
        public float spreadInterval = 4.0f;
        public float spreadIntensityThreshold = 0.65f;

        [Header("Controlled Fire Spread")]
        public int maxActiveFires = 12;
        public float heatTransferRadius = 4.2f;
        public float heatTransferInterval = 0.6f;
        public float heatPerSecondToNeighbors = 0.22f;
        public float waterCoolingRate = 0.90f;
        public float passiveCoolingRate = 0.06f;
        public float extinguishedImmunityDuration = 40f;
    }
}
