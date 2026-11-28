using System;
using FlameAndBlame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

namespace FlameAndBlame.Player
{
    public sealed class PlayerInputReader : IInputReader, IInitializable, IDisposable
    {
        private readonly InputActionAsset _sourceAsset;
        private InputActionAsset _runtimeAsset;

        private InputActionMap _playerMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _attackAction;
        private InputAction _jumpAction;
        private InputAction _interactAction;
        private InputAction _sprintAction;
        private InputAction _previousAction;
        private InputAction _nextAction;

        private InputAction _dropHoseAction;
        private InputAction _restartAction;
        private InputAction _toggleCursorAction;

        public Vector2 MoveInput => _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
        public Vector2 LookInput => _lookAction != null ? _lookAction.ReadValue<Vector2>() : Vector2.zero;
        public bool IsAttackHeld => _attackAction != null && _attackAction.IsPressed();
        public bool IsSprintHeld => _sprintAction != null && _sprintAction.IsPressed();

        public event Action OnJumpPressed;
        public event Action OnInteractPressed;
        public event Action OnDropHosePressed;
        public event Action OnRestartPressed;
        public event Action OnToggleCursorPressed;
        public event Action OnSelectHosePressed;
        public event Action OnSelectAxePressed;

        public PlayerInputReader(InputActionAsset inputActions)
        {
            _sourceAsset = inputActions;
        }

        public void Initialize()
        {
            if (_sourceAsset != null)
            {
                _runtimeAsset = UnityEngine.Object.Instantiate(_sourceAsset);
                _playerMap = _runtimeAsset.FindActionMap("Player", true);
                _moveAction = _playerMap.FindAction("Move", true);
                _lookAction = _playerMap.FindAction("Look", true);
                _attackAction = _playerMap.FindAction("Attack", true);
                _jumpAction = _playerMap.FindAction("Jump", true);
                _interactAction = _playerMap.FindAction("Interact", true);
                _sprintAction = _playerMap.FindAction("Sprint", true);
                _previousAction = _playerMap.FindAction("Previous", false);
                _nextAction = _playerMap.FindAction("Next", false);

                _jumpAction.performed += HandleJump;
                // Interact uses a Hold interaction in the template asset; started fires immediately on press.
                _interactAction.started += HandleInteract;
                if (_previousAction != null) _previousAction.performed += HandleSelectHose;
                if (_nextAction != null) _nextAction.performed += HandleSelectAxe;
                _playerMap.Enable();
            }

            _dropHoseAction = new InputAction("DropHose", InputActionType.Button, "<Keyboard>/g");
            _restartAction = new InputAction("Restart", InputActionType.Button, "<Keyboard>/r");
            _toggleCursorAction = new InputAction("ToggleCursor", InputActionType.Button, "<Keyboard>/escape");

            _dropHoseAction.performed += HandleDropHose;
            _restartAction.performed += HandleRestart;
            _toggleCursorAction.performed += HandleToggleCursor;

            _dropHoseAction.Enable();
            _restartAction.Enable();
            _toggleCursorAction.Enable();
        }

        public void Dispose()
        {
            if (_jumpAction != null)
            {
                _jumpAction.performed -= HandleJump;
            }

            if (_interactAction != null)
            {
                _interactAction.started -= HandleInteract;
            }

            if (_previousAction != null)
            {
                _previousAction.performed -= HandleSelectHose;
            }

            if (_nextAction != null)
            {
                _nextAction.performed -= HandleSelectAxe;
            }

            if (_playerMap != null)
            {
                _playerMap.Disable();
            }

            if (_runtimeAsset != null)
            {
                UnityEngine.Object.Destroy(_runtimeAsset);
                _runtimeAsset = null;
            }

            CleanupExtraAction(ref _dropHoseAction, HandleDropHose);
            CleanupExtraAction(ref _restartAction, HandleRestart);
            CleanupExtraAction(ref _toggleCursorAction, HandleToggleCursor);
        }

        private static void CleanupExtraAction(ref InputAction action, Action<InputAction.CallbackContext> handler)
        {
            if (action == null)
            {
                return;
            }

            action.performed -= handler;
            action.Disable();
            action.Dispose();
            action = null;
        }

        private void HandleJump(InputAction.CallbackContext ctx) => OnJumpPressed?.Invoke();
        private void HandleInteract(InputAction.CallbackContext ctx) => OnInteractPressed?.Invoke();
        private void HandleDropHose(InputAction.CallbackContext ctx) => OnDropHosePressed?.Invoke();
        private void HandleRestart(InputAction.CallbackContext ctx) => OnRestartPressed?.Invoke();
        private void HandleToggleCursor(InputAction.CallbackContext ctx) => OnToggleCursorPressed?.Invoke();
        private void HandleSelectHose(InputAction.CallbackContext ctx) => OnSelectHosePressed?.Invoke();
        private void HandleSelectAxe(InputAction.CallbackContext ctx) => OnSelectAxePressed?.Invoke();
    }
}
