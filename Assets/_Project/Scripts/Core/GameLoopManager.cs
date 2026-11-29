using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

namespace FlameAndBlame.Core
{
    public sealed class BlameService : IBlameTrackerService, IDamageService, IInitializable, IDisposable
    {
        public const int FireExtinguishedRewardDollars = 150;
        public const int CatRescuedRewardDollars = 300;
        public const int PersonRescuedRewardDollars = 500;

        private readonly SignalBus _signalBus;
        private readonly List<BlameIncident> _incidents = new List<BlameIncident>(64);
        private ShiftReceiptSnapshot _receipt;

        public int TotalDamageDollars { get; private set; }
        public int TotalEarnedDollars { get; private set; }
        public int ShiftPaycheckDollars => TotalEarnedDollars - TotalDamageDollars;
        public IReadOnlyList<BlameIncident> RecentIncidents { get; }

        public BlameService(SignalBus signalBus)
        {
            _signalBus = signalBus;
            RecentIncidents = _incidents.AsReadOnly();
        }

        public void Initialize()
        {
            _signalBus.Subscribe<FireExtinguishedOneSignal>(HandleFireExtinguished);
            _signalBus.Subscribe<RescueTargetSavedSignal>(HandleRescueTargetSaved);
        }

        public void Dispose()
        {
            _signalBus.TryUnsubscribe<FireExtinguishedOneSignal>(HandleFireExtinguished);
            _signalBus.TryUnsubscribe<RescueTargetSavedSignal>(HandleRescueTargetSaved);
        }

        public void RecordIncident(BlameCategory category, string description, int dollars, Vector3 worldPos)
        {
            if (_receipt != null)
            {
                return;
            }

            if (dollars < 0)
            {
                dollars = 0;
            }

            if (dollars > 0)
            {
                TotalDamageDollars += dollars;
            }

            string label = string.IsNullOrEmpty(description) ? category.ToString() : description;
            _incidents.Add(new BlameIncident(category, label, dollars, 1));

            _signalBus.Fire(new BlameIncidentRecordedSignal(category, label, dollars, TotalDamageDollars, worldPos));
            if (dollars > 0)
            {
                _signalBus.Fire(new DamageAddedSignal(dollars, TotalDamageDollars, worldPos));
                _signalBus.Fire(new PaycheckChangedSignal(ShiftPaycheckDollars, TotalEarnedDollars, TotalDamageDollars, -dollars));
            }
        }

        private void HandleFireExtinguished(FireExtinguishedOneSignal _)
        {
            Award(FireExtinguishedRewardDollars);
        }

        private void HandleRescueTargetSaved(RescueTargetSavedSignal signal)
        {
            int reward = signal.Kind == RescueTargetKind.Cat ? CatRescuedRewardDollars : PersonRescuedRewardDollars;
            Award(reward);
        }

        private void Award(int reward)
        {
            if (_receipt != null)
            {
                return;
            }

            TotalEarnedDollars += reward;
            _signalBus.Fire(new PaycheckChangedSignal(ShiftPaycheckDollars, TotalEarnedDollars, TotalDamageDollars, reward));
        }

        public void AddDamage(int dollars, Vector3 worldPos)
        {
            if (dollars <= 0)
            {
                return;
            }

            RecordIncident(BlameCategory.Property, "Collateral Property Damage", dollars, worldPos);
        }

        public void BuildAggregatedReceipt(List<BlameIncident> output)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();
            for (int i = 0; i < _incidents.Count; i++)
            {
                BlameIncident item = _incidents[i];
                int existingIndex = -1;
                for (int j = 0; j < output.Count; j++)
                {
                    if (output[j].Category == item.Category &&
                        string.Equals(output[j].Description, item.Description, StringComparison.Ordinal))
                    {
                        existingIndex = j;
                        break;
                    }
                }

                if (existingIndex >= 0)
                {
                    BlameIncident prev = output[existingIndex];
                    output[existingIndex] = new BlameIncident(
                        prev.Category,
                        prev.Description,
                        prev.CostDollars + item.CostDollars,
                        prev.Count + item.Count);
                }
                else
                {
                    output.Add(item);
                }
            }

            output.Sort((a, b) =>
            {
                int byCost = b.CostDollars.CompareTo(a.CostDollars);
                if (byCost != 0)
                {
                    return byCost;
                }

                int byCategory = a.Category.CompareTo(b.Category);
                return byCategory != 0 ? byCategory : string.CompareOrdinal(a.Description, b.Description);
            });
        }

        public ShiftReceiptSnapshot CloseShift(int rescued, int rescueTotal, int activeFires)
        {
            if (_receipt == null)
            {
                var incidents = new List<BlameIncident>();
                BuildAggregatedReceipt(incidents);
                _receipt = new ShiftReceiptSnapshot(rescued, rescueTotal, activeFires,
                    TotalEarnedDollars, TotalDamageDollars, incidents);
            }

            return _receipt;
        }
    }

    public sealed class GameLoopService : IGameLoopService, IInitializable, ILateTickable, IDisposable
    {
        private readonly SignalBus _signalBus;
        private readonly IInputReader _inputReader;
        private readonly IFireRegistry _fireRegistry;
        private readonly IRescueRegistry _rescueRegistry;
        private readonly IBlameTrackerService _blameTracker;
        private bool _checkPending;
        private bool _restarting;

        public bool HasWon { get; private set; }
        public bool IsCursorLocked { get; private set; }

        public GameLoopService(
            SignalBus signalBus,
            IInputReader inputReader,
            IFireRegistry fireRegistry,
            IRescueRegistry rescueRegistry,
            IBlameTrackerService blameTracker)
        {
            _signalBus = signalBus;
            _inputReader = inputReader;
            _fireRegistry = fireRegistry;
            _rescueRegistry = rescueRegistry;
            _blameTracker = blameTracker;
        }

        public void Initialize()
        {
            GameLayers.ApplyCollisionMatrix();
            SetCursorLocked(true);

            _inputReader.OnRestartPressed += RestartScene;
            _inputReader.OnToggleCursorPressed += ToggleCursorLock;
            _signalBus.Subscribe<FireExtinguishedOneSignal>(HandleFireExtinguished);
            _signalBus.Subscribe<RescueTargetSavedSignal>(HandleRescueTargetSaved);
        }

        public void Dispose()
        {
            _inputReader.OnRestartPressed -= RestartScene;
            _inputReader.OnToggleCursorPressed -= ToggleCursorLock;
            _signalBus.TryUnsubscribe<FireExtinguishedOneSignal>(HandleFireExtinguished);
            _signalBus.TryUnsubscribe<RescueTargetSavedSignal>(HandleRescueTargetSaved);
        }

        public void RestartScene()
        {
            _restarting = true;
            Time.timeScale = 1f;
            Scene active = SceneManager.GetActiveScene();
            SceneManager.LoadScene(active.buildIndex >= 0 ? active.buildIndex : 0);
        }

        public void ToggleCursorLock()
        {
            SetCursorLocked(!IsCursorLocked);
        }

        public void SetCursorLocked(bool locked)
        {
            IsCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleFireExtinguished(FireExtinguishedOneSignal _)
        {
            QueueWinCheck();
        }

        private void HandleRescueTargetSaved(RescueTargetSavedSignal _)
        {
            QueueWinCheck();
        }

        private void QueueWinCheck()
        {
            // A real objective completion can queue a check. Unregistering scene objects cannot.
            _checkPending |= _fireRegistry.ActiveFireCount == 0 &&
                _rescueRegistry.RescuedCount == _rescueRegistry.TotalCount;
        }

        public void LateTick()
        {
            if (!_checkPending || HasWon || _restarting)
            {
                return;
            }

            _checkPending = false;
            int activeFires = _fireRegistry.ActiveFireCount;
            int rescued = _rescueRegistry.RescuedCount;
            int rescueTotal = _rescueRegistry.TotalCount;

            if (activeFires == 0 && rescued == rescueTotal &&
                (_fireRegistry.TotalFireCount > 0 || rescueTotal > 0))
            {
                ShiftReceiptSnapshot receipt = _blameTracker.CloseShift(rescued, rescueTotal, activeFires);
                HasWon = true;
                _signalBus.Fire(new AllObjectivesCompletedSignal(receipt));
            }
        }
    }
}
