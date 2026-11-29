using System.Collections.Generic;
using FlameAndBlame.Core;
using Zenject;

namespace FlameAndBlame.Rescue
{
    public sealed class RescueRegistry : IRescueRegistry
    {
        private readonly SignalBus _signalBus;
        private readonly List<IRescueTarget> _targets = new List<IRescueTarget>();
        private readonly HashSet<IRescueTarget> _rewardedTargets = new HashSet<IRescueTarget>();

        public int RescuedCount { get; private set; }
        public int TotalCount => _targets.Count;
        public IReadOnlyList<IRescueTarget> Targets => _targets;

        public RescueRegistry(SignalBus signalBus)
        {
            _signalBus = signalBus;
        }

        public void Register(IRescueTarget target)
        {
            if (target == null || _targets.Contains(target))
            {
                return;
            }

            _targets.Add(target);
            RecalculateRescued();
            _signalBus.Fire(new RescueCountChangedSignal(RescuedCount, TotalCount));
        }

        public void Unregister(IRescueTarget target)
        {
            if (target == null || !_targets.Remove(target))
            {
                return;
            }

            RecalculateRescued();
            _signalBus.Fire(new RescueCountChangedSignal(RescuedCount, TotalCount));
        }

        public void NotifyRescued(IRescueTarget target)
        {
            if (target == null || !_targets.Contains(target) || !target.IsRescued || !_rewardedTargets.Add(target))
            {
                return;
            }

            RecalculateRescued();
            _signalBus.Fire(new RescueTargetSavedSignal(target.Kind, target.CenterPosition));
            _signalBus.Fire(new RescueCountChangedSignal(RescuedCount, TotalCount));
        }

        private void RecalculateRescued()
        {
            int count = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                if (_targets[i].IsRescued)
                {
                    count++;
                }
            }
            RescuedCount = count;
        }
    }
}
