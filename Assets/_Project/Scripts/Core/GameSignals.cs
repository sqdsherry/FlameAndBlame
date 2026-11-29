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
        public ShiftReceiptSnapshot Receipt { get; }

        public AllObjectivesCompletedSignal(ShiftReceiptSnapshot receipt)
        {
            Receipt = receipt;
        }
    }

    public readonly struct BlameIncidentRecordedSignal
    {
        public readonly BlameCategory Category;
        public readonly string Description;
        public readonly int DeltaDollars;
        public readonly int TotalDollars;
        public readonly Vector3 WorldPos;

        public BlameIncidentRecordedSignal(
            BlameCategory category,
            string description,
            int deltaDollars,
            int totalDollars,
            Vector3 worldPos)
        {
            Category = category;
            Description = description;
            DeltaDollars = deltaDollars;
            TotalDollars = totalDollars;
            WorldPos = worldPos;
        }
    }

    public readonly struct ToolEquippedSignal
    {
        public readonly int ToolSlot;
        public readonly string ToolName;

        public ToolEquippedSignal(int toolSlot, string toolName)
        {
            ToolSlot = toolSlot;
            ToolName = toolName;
        }
    }

    public readonly struct AxeSwungSignal
    {
        public readonly bool HitSomething;
        public readonly Vector3 HitPoint;
        public readonly bool HitWood;

        public AxeSwungSignal(bool hitSomething, Vector3 hitPoint, bool hitWood)
        {
            HitSomething = hitSomething;
            HitPoint = hitPoint;
            HitWood = hitWood;
        }
    }

    public readonly struct StructureCharredSignal
    {
        public readonly Vector3 WorldPos;

        public StructureCharredSignal(Vector3 worldPos)
        {
            WorldPos = worldPos;
        }
    }

    public readonly struct StructureCollapsedSignal
    {
        public readonly Vector3 WorldPos;
        public readonly int DamageDollars;

        public StructureCollapsedSignal(Vector3 worldPos, int damageDollars)
        {
            WorldPos = worldPos;
            DamageDollars = damageDollars;
        }
    }

    public readonly struct FireIgnitedSignal
    {
        public readonly Vector3 WorldPos;

        public FireIgnitedSignal(Vector3 worldPos)
        {
            WorldPos = worldPos;
        }
    }

    public readonly struct PaycheckChangedSignal
    {
        public readonly int PaycheckDollars;
        public readonly int EarnedDollars;
        public readonly int DamageDollars;
        public readonly int DeltaDollars;

        public PaycheckChangedSignal(int paycheckDollars, int earnedDollars, int damageDollars, int deltaDollars)
        {
            PaycheckDollars = paycheckDollars;
            EarnedDollars = earnedDollars;
            DamageDollars = damageDollars;
            DeltaDollars = deltaDollars;
        }
    }
}
