using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "RescueConfig", menuName = "FlameAndBlame/Configs/Rescue Config")]
    public class RescueConfig : ScriptableObject
    {
        [Header("Masses (kg)")]
        public float catMass = 4.5f;
        public float childMass = 18f;
        public float adultMass = 42f;

        [Header("Throw Speeds (m/s)")]
        public float catThrowSpeed = 14f;
        public float childThrowSpeed = 10f;
        public float adultThrowSpeed = 6.5f;

        [Header("Carry Speed Multipliers")]
        public float catCarrySpeedMult = 1.0f;
        public float childCarrySpeedMult = 0.88f;
        public float adultCarrySpeedMult = 0.72f;

        [Header("R.E.P.O. Highlight")]
        public float maxHighlightDistance = 24f;
        public float highlightFadeSpeed = 8f;
        public Color highlightColor = new Color(0.24f, 0.96f, 0.78f, 1f);
        public Color bracketColor = new Color(1.0f, 0.86f, 0.24f, 1f);
        public float highlightEmissionIntensity = 1.8f;

        public float GetMass(RescueTargetKind kind)
        {
            switch (kind)
            {
                case RescueTargetKind.Cat: return catMass;
                case RescueTargetKind.Child: return childMass;
                case RescueTargetKind.Adult: return adultMass;
                default: return childMass;
            }
        }

        public float GetThrowSpeed(RescueTargetKind kind)
        {
            switch (kind)
            {
                case RescueTargetKind.Cat: return catThrowSpeed;
                case RescueTargetKind.Child: return childThrowSpeed;
                case RescueTargetKind.Adult: return adultThrowSpeed;
                default: return childThrowSpeed;
            }
        }

        public float GetCarrySpeedMultiplier(RescueTargetKind kind)
        {
            switch (kind)
            {
                case RescueTargetKind.Cat: return catCarrySpeedMult;
                case RescueTargetKind.Child: return childCarrySpeedMult;
                case RescueTargetKind.Adult: return adultCarrySpeedMult;
                default: return childCarrySpeedMult;
            }
        }
    }
}
