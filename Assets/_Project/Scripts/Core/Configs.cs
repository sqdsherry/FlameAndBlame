using UnityEngine;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "PlayerMovementConfig", menuName = "FlameAndBlame/Configs/Player Movement Config")]
    public class PlayerMovementConfig : ScriptableObject
    {
        public float walkSpeed = 6.5f;
        public float sprintSpeed = 9.5f;
        public float jumpHeight = 1.5f;
        public float gravity = -22f;
        public float lookSensitivity = 0.14f;
        public float groundDrag = 10f;
        public float airDrag = 0.85f;
        public float slamSpeedThreshold = 7.5f;
        public float playerMassPushFactor = 1.2f;
        public float climbSpeed = 5.5f;
        public float hardLandingSpeedThreshold = 9.5f;
    }
}
