using UnityEngine;

namespace FlameAndBlame.Core
{
    public static class GameLayers
    {
        public const int Default = 0;
        public const int Environment = 6;
        public const int Player = 7;
        public const int Teammate = 8;
        public const int InteractableProp = 9;
        public const int Fire = 10;
        public const int WaterIgnore = 11;

        public const int EnvironmentMask = 1 << Environment;
        public const int PlayerMask = 1 << Player;
        public const int TeammateMask = 1 << Teammate;
        public const int InteractableMask = 1 << InteractableProp;
        public const int FireMask = 1 << Fire;
        public const int SolidWaterMask = (1 << Default) | (1 << Environment) | (1 << Teammate) | (1 << InteractableProp);

        public const float PlayableMinX = -24f;
        public const float PlayableMaxX = 24f;
        public const float PlayableMinZ = -26f;
        public const float PlayableMaxZ = 22f;
        public const float VoidMinY = -5f;
        public const float FireMaxY = 12f;

        public static bool IsOutOfPlayableBounds(Vector3 pos)
        {
            return pos.y < VoidMinY
                || pos.x < PlayableMinX || pos.x > PlayableMaxX
                || pos.z < PlayableMinZ || pos.z > PlayableMaxZ;
        }

        public static bool IsValidFirePose(Vector3 position, Quaternion rotation)
        {
            return float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z)
                && !IsOutOfPlayableBounds(position) && position.y <= FireMaxY
                && float.IsFinite(rotation.x) && float.IsFinite(rotation.y)
                && float.IsFinite(rotation.z) && float.IsFinite(rotation.w)
                && Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1f) < 0.01f;
        }

        public static void ApplyCollisionMatrix()
        {
            for (int layer = 0; layer < 32; layer++)
            {
                Physics.IgnoreLayerCollision(Fire, layer, true);
                Physics.IgnoreLayerCollision(WaterIgnore, layer, true);
            }

            int[] solidLayers = { Default, Environment, Player, Teammate, InteractableProp };
            for (int i = 0; i < solidLayers.Length; i++)
            {
                for (int j = i; j < solidLayers.Length; j++)
                {
                    Physics.IgnoreLayerCollision(solidLayers[i], solidLayers[j], false);
                }
            }
        }
    }
}
