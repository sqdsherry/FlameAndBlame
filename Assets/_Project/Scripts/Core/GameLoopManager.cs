using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zenject;

namespace FlameAndBlame.Core
{
    public sealed class DamageService : IDamageService
    {
        private readonly SignalBus _signalBus;

        public int TotalDamageDollars { get; private set; }

        public DamageService(SignalBus signalBus)
        {
            _signalBus = signalBus;
        }

        public void AddDamage(int dollars, Vector3 worldPos)
        {
            if (dollars <= 0)
            {
                return;
            }

            TotalDamageDollars += dollars;
            _signalBus.Fire(new DamageAddedSignal(dollars, TotalDamageDollars, worldPos));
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
