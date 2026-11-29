using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlameAndBlame.Core
{
    public readonly struct WaterHitInfo
    {
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly Vector3 Direction;
        public readonly float ExtinguishPower;
        public readonly float PushForce;
        public readonly float DeltaTime;
        public readonly GameObject Source;

        public WaterHitInfo(
            Vector3 point,
            Vector3 normal,
            Vector3 direction,
            float extinguishPower,
            float pushForce,
            float deltaTime,
            GameObject source)
        {
            Point = point;
            Normal = normal;
            Direction = direction;
            ExtinguishPower = extinguishPower;
            PushForce = pushForce;
            DeltaTime = deltaTime;
            Source = source;
        }
    }

    public interface IWaterInteractable
    {
        void OnWaterHit(in WaterHitInfo hitInfo);
    }

    public interface IChoppable
    {
        void OnAxeChop(Vector3 hitPoint, Vector3 hitDirection, float damage, GameObject attacker);
    }

    public interface IHeatReceiver
    {
        void ApplyHeat(float heatAmount, Vector3 sourcePos);
    }

    public interface IImpactBreakable
    {
        void ApplyImpactDamage(float impactSpeed);
    }

    public interface IKnockbackReceiver
    {
        void ApplyImpulse(Vector3 impulse, Vector3 worldHitPoint, GameObject source = null);
    }

    public interface IInteractable
    {
        string PromptText { get; }
        bool CanInteract(GameObject interactor);
        void Interact(GameObject interactor);
    }

    public interface IInputReader
    {
        Vector2 MoveInput { get; }
        Vector2 LookInput { get; }
        bool IsAttackHeld { get; }
        bool IsSprintHeld { get; }

        event Action OnJumpPressed;
        event Action OnInteractPressed;
        event Action OnDropHosePressed;
        event Action OnRestartPressed;
        event Action OnToggleCursorPressed;
        event Action OnSelectHosePressed;
        event Action OnSelectAxePressed;
    }

    public interface IGameLoopService
    {
        bool HasWon { get; }
        bool IsCursorLocked { get; }
        void RestartScene();
        void ToggleCursorLock();
        void SetCursorLocked(bool locked);
    }

    public enum BlameCategory
    {
        Property,
        Appliance,
        Explosion,
        Structural,
        Barricade,
        RescueChaos,
        StyleBonus
    }

    public readonly struct BlameIncident
    {
        public readonly BlameCategory Category;
        public readonly string Description;
        public readonly int CostDollars;
        public readonly int Count;

        public BlameIncident(BlameCategory category, string description, int costDollars, int count = 1)
        {
            Category = category;
            Description = description;
            CostDollars = costDollars;
            Count = count;
        }
    }

    public sealed class ShiftReceiptSnapshot
    {
        public int Rescued { get; }
        public int RescueTotal { get; }
        public int ActiveFires { get; }
        public int EarnedDollars { get; }
        public int DamageDollars { get; }
        public int PaycheckDollars => EarnedDollars - DamageDollars;
        public IReadOnlyList<BlameIncident> Incidents { get; }

        internal ShiftReceiptSnapshot(int rescued, int rescueTotal, int activeFires,
            int earnedDollars, int damageDollars, List<BlameIncident> incidents)
        {
            Rescued = rescued;
            RescueTotal = rescueTotal;
            ActiveFires = activeFires;
            EarnedDollars = earnedDollars;
            DamageDollars = damageDollars;
            Incidents = incidents.AsReadOnly();
        }
    }

    public interface IBlameTrackerService
    {
        int TotalDamageDollars { get; }
        int TotalEarnedDollars { get; }
        int ShiftPaycheckDollars { get; }
        IReadOnlyList<BlameIncident> RecentIncidents { get; }
        void RecordIncident(BlameCategory category, string description, int dollars, Vector3 worldPos);
        void BuildAggregatedReceipt(List<BlameIncident> output);
        ShiftReceiptSnapshot CloseShift(int rescued, int rescueTotal, int activeFires);
    }

    public interface IDamageService
    {
        int TotalDamageDollars { get; }
        void AddDamage(int dollars, Vector3 worldPos);
    }

    public interface IFireTarget
    {
        Vector3 Position { get; }
        bool IsBurning { get; }
        bool IsExtinguished { get; }
        bool HasEverBurned { get; }
        float Intensity { get; }
    }

    public interface IFireRegistry
    {
        int ActiveFireCount { get; }
        int TotalFireCount { get; }
        bool CanIgniteMoreFires { get; }
        IReadOnlyList<IFireTarget> Fires { get; }
        void Register(IFireTarget fire);
        void Unregister(IFireTarget fire);
        void NotifyFireStateChanged(IFireTarget fire, bool extinguishedNow);
    }

    public enum RescueTargetKind
    {
        Cat,
        Child,
        Adult
    }

    public interface IRescueTarget
    {
        RescueTargetKind Kind { get; }
        string DisplayName { get; }
        float MassKg { get; }
        bool IsRescued { get; }
        bool IsCarried { get; }
        Bounds HighlightBounds { get; }
        Vector3 CenterPosition { get; }
        float HighlightWeight { get; }
        void SetHighlightWeight(float weight01);
        void MarkRescued(Vector3 padPos);
    }

    public interface IRescueRegistry
    {
        int RescuedCount { get; }
        int TotalCount { get; }
        IReadOnlyList<IRescueTarget> Targets { get; }
        void Register(IRescueTarget target);
        void Unregister(IRescueTarget target);
        void NotifyRescued(IRescueTarget target);
    }
}
