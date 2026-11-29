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

        public int TotalDamageDollars { get; private set; }
        public int TotalEarnedDollars { get; private set; }
        public int ShiftPaycheckDollars => TotalEarnedDollars - TotalDamageDollars;
        public IReadOnlyList<BlameIncident> RecentIncidents => _incidents;

        public BlameService(SignalBus signalBus)
        {
            _signalBus = signalBus;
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
            TotalEarnedDollars += FireExtinguishedRewardDollars;
            _signalBus.Fire(new PaycheckChangedSignal(ShiftPaycheckDollars, TotalEarnedDollars, TotalDamageDollars, FireExtinguishedRewardDollars));
        }

        private void HandleRescueTargetSaved(RescueTargetSavedSignal signal)
        {
            int reward = signal.Kind == RescueTargetKind.Cat ? CatRescuedRewardDollars : PersonRescuedRewardDollars;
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

            output.Sort((a, b) => b.CostDollars.CompareTo(a.CostDollars));
        }
    }

    public sealed class GameLoopService : IGameLoopService, IInitializable, IDisposable
    {
        private readonly SignalBus _signalBus;
        private readonly IInputReader _inputReader;
        private readonly IFireRegistry _fireRegistry;
        private readonly IRescueRegistry _rescueRegistry;

        public bool HasWon { get; private set; }
        public bool IsCursorLocked { get; private set; }

        public GameLoopService(
            SignalBus signalBus,
            IInputReader inputReader,
            IFireRegistry fireRegistry,
            IRescueRegistry rescueRegistry)
        {
            _signalBus = signalBus;
            _inputReader = inputReader;
            _fireRegistry = fireRegistry;
            _rescueRegistry = rescueRegistry;
        }

        public void Initialize()
        {
            GameLayers.ApplyCollisionMatrix();
            SetCursorLocked(true);

            _inputReader.OnRestartPressed += RestartScene;
            _inputReader.OnToggleCursorPressed += ToggleCursorLock;
            _signalBus.Subscribe<AllFiresExtinguishedSignal>(HandleObjectiveProgress);
            _signalBus.Subscribe<RescueCountChangedSignal>(HandleRescueCountChanged);
        }

        public void Dispose()
        {
            _inputReader.OnRestartPressed -= RestartScene;
            _inputReader.OnToggleCursorPressed -= ToggleCursorLock;
            _signalBus.TryUnsubscribe<AllFiresExtinguishedSignal>(HandleObjectiveProgress);
            _signalBus.TryUnsubscribe<RescueCountChangedSignal>(HandleRescueCountChanged);
        }

        public void RestartScene()
        {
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

        private void HandleObjectiveProgress()
        {
            EvaluateWinCondition();
        }

        private void HandleRescueCountChanged(RescueCountChangedSignal _)
        {
            EvaluateWinCondition();
        }

        private void EvaluateWinCondition()
        {
            if (HasWon)
            {
                return;
            }

            if (_fireRegistry.TotalFireCount == 0 && _rescueRegistry.TotalCount == 0)
            {
                return;
            }

            bool firesDone = _fireRegistry.ActiveFireCount == 0;
            bool rescueDone = _rescueRegistry.TotalCount == 0 || _rescueRegistry.RescuedCount >= _rescueRegistry.TotalCount;

            if (firesDone && rescueDone)
            {
                HasWon = true;
                _signalBus.Fire(new AllObjectivesCompletedSignal());
            }
        }
    }
}
