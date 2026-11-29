using System.Collections.Generic;
using FlameAndBlame.Core;
using Zenject;

namespace FlameAndBlame.Fire
{
    public sealed class FireRegistry : IFireRegistry
    {
        private readonly SignalBus _signalBus;
        private readonly FireConfig _fireConfig;
        private readonly List<IFireTarget> _fires = new List<IFireTarget>();
        private readonly HashSet<IFireTarget> _burningFires = new HashSet<IFireTarget>();

        public int ActiveFireCount { get; private set; }
        public int TotalFireCount { get; private set; }
        public bool CanIgniteMoreFires => _fireConfig == null || ActiveFireCount < _fireConfig.maxActiveFires;
        public IReadOnlyList<IFireTarget> Fires => _fires;

        public FireRegistry(SignalBus signalBus, [InjectOptional] FireConfig fireConfig)
        {
            _signalBus = signalBus;
            _fireConfig = fireConfig;
        }

        public void Register(IFireTarget fire)
        {
            if (fire == null || _fires.Contains(fire))
            {
                return;
            }

            _fires.Add(fire);
            if (fire.IsBurning)
            {
                _burningFires.Add(fire);
            }

            RecalculateCounts();
            _signalBus.Fire(new FireCountChangedSignal(ActiveFireCount, TotalFireCount));
        }

        public void Unregister(IFireTarget fire)
        {
            if (fire == null || !_fires.Remove(fire))
            {
                return;
            }

            _burningFires.Remove(fire);
            RecalculateCounts();
            _signalBus.Fire(new FireCountChangedSignal(ActiveFireCount, TotalFireCount));
        }

        public void NotifyFireStateChanged(IFireTarget fire, bool extinguishedNow)
        {
            if (fire == null || !_fires.Contains(fire))
            {
                return;
            }

            bool extinguished = false;
            if (fire.IsBurning)
            {
                _burningFires.Add(fire);
            }
            else
            {
                extinguished = _burningFires.Remove(fire) && extinguishedNow && fire.IsExtinguished;
            }

            RecalculateCounts();
            if (extinguished)
            {
                _signalBus.Fire(new FireExtinguishedOneSignal(fire.Position));
            }

            _signalBus.Fire(new FireCountChangedSignal(ActiveFireCount, TotalFireCount));
            if (extinguished && ActiveFireCount == 0 && TotalFireCount > 0)
            {
                _signalBus.Fire(new AllFiresExtinguishedSignal());
            }
        }

        private void RecalculateCounts()
        {
            int active = 0;
            int total = 0;
            for (int i = 0; i < _fires.Count; i++)
            {
                IFireTarget target = _fires[i];
                if (target.IsBurning)
                {
                    active++;
                }

                if (target.HasEverBurned)
                {
                    total++;
                }
            }

            ActiveFireCount = active;
            TotalFireCount = total;
        }
    }
}
