using UnityEngine;

namespace FlameAndBlame.Core
{
    public readonly struct FireCountChangedSignal
    {
        public readonly int Remaining;
        public readonly int Total;

        public FireCountChangedSignal(int remaining, int total)
        {
            Remaining = remaining;
            Total = total;
        }
    }

    public readonly struct DamageAddedSignal
    {
        public readonly int DeltaDollars;
        public readonly int TotalDollars;
        public readonly Vector3 WorldPos;

        public DamageAddedSignal(int deltaDollars, int totalDollars, Vector3 worldPos)
        {
            DeltaDollars = deltaDollars;
            TotalDollars = totalDollars;
            WorldPos = worldPos;
        }
    }

    public readonly struct WaterSprayTickSignal
    {
        public readonly bool IsSpraying;
        public readonly float Pressure01;
        public readonly Vector3 MuzzlePos;
        public readonly Vector3 HitPoint;
        public readonly bool HasHit;

        public WaterSprayTickSignal(bool isSpraying, float pressure01, Vector3 muzzlePos, Vector3 hitPoint, bool hasHit)
        {
            IsSpraying = isSpraying;
            Pressure01 = pressure01;
            MuzzlePos = muzzlePos;
            HitPoint = hitPoint;
            HasHit = hasHit;
        }
    }

    public readonly struct PlayerSlamSignal
    {
        public readonly float ImpactSpeed;
        public readonly Vector3 WorldPos;

        public PlayerSlamSignal(float impactSpeed, Vector3 worldPos)
        {
            ImpactSpeed = impactSpeed;
            WorldPos = worldPos;
        }
    }

    public readonly struct PropImpactSignal
    {
        public readonly Vector3 WorldPos;
        public readonly float ImpulseStrength;

        public PropImpactSignal(Vector3 worldPos, float impulseStrength)
        {
            WorldPos = worldPos;
            ImpulseStrength = impulseStrength;
        }
    }

    public readonly struct TeammateKnockedBackSignal
    {
        public readonly Vector3 WorldPos;

        public TeammateKnockedBackSignal(Vector3 worldPos)
        {
            WorldPos = worldPos;
        }
    }

    public readonly struct GasExplosionSignal
    {
        public readonly Vector3 WorldPos;
        public readonly float Radius;

        public GasExplosionSignal(Vector3 worldPos, float radius)
        {
            WorldPos = worldPos;
            Radius = radius;
        }
    }

    public readonly struct FireExtinguishedOneSignal
    {
        public readonly Vector3 WorldPos;

        public FireExtinguishedOneSignal(Vector3 worldPos)
        {
            WorldPos = worldPos;
        }
    }

    public readonly struct AllFiresExtinguishedSignal
    {
    }

    public readonly struct InteractionPromptSignal
    {
        public readonly string PromptText;

        public InteractionPromptSignal(string promptText)
        {
            PromptText = promptText;
        }
    }

    public readonly struct PlayerLandedSignal
    {
        public readonly float FallSpeed;
        public readonly Vector3 WorldPos;

        public PlayerLandedSignal(float fallSpeed, Vector3 worldPos)
        {
            FallSpeed = fallSpeed;
            WorldPos = worldPos;
        }
    }

    public readonly struct TrampolineBounceSignal
    {
        public readonly Vector3 WorldPos;
        public readonly float LaunchSpeed;
        public readonly bool IsPlayer;

        public TrampolineBounceSignal(Vector3 worldPos, float launchSpeed, bool isPlayer)
        {
            WorldPos = worldPos;
            LaunchSpeed = launchSpeed;
            IsPlayer = isPlayer;
        }
    }

    public readonly struct FloorBreachedSignal
    {
        public readonly Vector3 WorldPos;
        public readonly int DamageDollars;

        public FloorBreachedSignal(Vector3 worldPos, int damageDollars)
        {
            WorldPos = worldPos;
            DamageDollars = damageDollars;
        }
    }

    public readonly struct RescueCountChangedSignal
    {
        public readonly int Rescued;
        public readonly int Total;

        public RescueCountChangedSignal(int rescued, int total)
        {
            Rescued = rescued;
            Total = total;
        }
    }

    public readonly struct RescueTargetSavedSignal
    {
        public readonly RescueTargetKind Kind;
        public readonly Vector3 WorldPos;

        public RescueTargetSavedSignal(RescueTargetKind kind, Vector3 worldPos)
        {
            Kind = kind;
            WorldPos = worldPos;
        }
    }

    public readonly struct RescueHitSignal
    {
        public readonly RescueTargetKind Kind;
        public readonly Vector3 WorldPos;

        public RescueHitSignal(RescueTargetKind kind, Vector3 worldPos)
        {
            Kind = kind;
            WorldPos = worldPos;
        }
    }

    public readonly struct AllObjectivesCompletedSignal
    {
    }
}
