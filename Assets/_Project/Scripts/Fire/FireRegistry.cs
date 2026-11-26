using System.Collections.Generic;
using FlameAndBlame.Core;
using Zenject;

namespace FlameAndBlame.Fire
{
    public sealed class FireRegistry : IFireRegistry
    {
        private readonly SignalBus _signalBus;
        private readonly List<IFireTarget> _fires = new List<IFireTarget>();

        public int ActiveFireCount { get; private set; }
        public int TotalFireCount => _fires.Count;
        public IReadOnlyList<IFireTarget> Fires => _fires;

        public FireRegistry(SignalBus signalBus)
        {
            _signalBus = signalBus;
        }

        public void Register(IFireTarget fire)
        {
            if (fire == null || _fires.Contains(fire))
            {
                return;
            }

            _fires.Add(fire);
            RecalculateCounts();
            _signalBus.Fire(new FireCountChangedSignal(ActiveFireCount, TotalFireCount));
        }

        public void Unregister(IFireTarget fire)
        {
            if (fire == null || !_fires.Remove(fire))
            {
                return;
            }

            RecalculateCounts();
            _signalBus.Fire(new FireCountChangedSignal(ActiveFireCount, TotalFireCount));
        }

        public void NotifyFireStateChanged(IFireTarget fire, bool extinguishedNow)
        {
            RecalculateCounts();
            _signalBus.Fire(new FireCountChangedSignal(ActiveFireCount, TotalFireCount));

            if (extinguishedNow)
            {
                _signalBus.Fire(new FireExtinguishedOneSignal(fire.Position));
                if (ActiveFireCount == 0 && TotalFireCount > 0)
                {
                    _signalBus.Fire(new AllFiresExtinguishedSignal());
                }
            }
        }

        private void RecalculateCounts()
        {
            int active = 0;
            for (int i = 0; i < _fires.Count; i++)
            {
                if (!_fires[i].IsExtinguished)
                {
                    active++;
                }
            }
            ActiveFireCount = active;
        }
    }
}
