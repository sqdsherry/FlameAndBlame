using System.Collections;
using System.Linq;
using FlameAndBlame.Core;
using FlameAndBlame.Fire;
using FlameAndBlame.Hydrant;
using FlameAndBlame.Player;
using FlameAndBlame.Props;
using FlameAndBlame.Teammate;
using FlameAndBlame.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;

namespace FlameAndBlame.Tests
{
    public class VerticalSlicePlayModeTests
    {
        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputSettings.BackgroundBehavior _prevBackgroundBehavior;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _prevEditorBehavior;
#endif

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _prevBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _prevEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.EnableDevice(_keyboard);
            InputSystem.EnableDevice(_mouse);

            SceneManager.LoadScene("MainGameScene");
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _prevBackgroundBehavior;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _prevEditorBehavior;
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_Boots_With_Zenject_And_All_Entities_Valid()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            Assert.IsNotNull(ctx, "SceneContext must exist");

            IFireRegistry fireRegistry = ctx.Container.Resolve<IFireRegistry>();
            IDamageService damageService = ctx.Container.Resolve<IDamageService>();
            IGameLoopService gameLoop = ctx.Container.Resolve<IGameLoopService>();

            Assert.AreEqual(7, fireRegistry.TotalFireCount);
            Assert.AreEqual(7, fireRegistry.ActiveFireCount);
            Assert.AreEqual(0, damageService.TotalDamageDollars);
            Assert.IsFalse(gameLoop.HasWon);

            TeammatePhysicsHybrid bob = Object.FindFirstObjectByType<TeammatePhysicsHybrid>();
            Assert.IsNotNull(bob);
            Assert.AreEqual(TeammatePhysicsHybrid.TeammateState.Walking, bob.CurrentState);
            Assert.IsTrue(bob.GetComponent<NavMeshAgent>().isOnNavMesh);

            HydrantNozzle nozzle = Object.FindFirstObjectByType<HydrantNozzle>();
            Assert.IsNotNull(nozzle);
            Assert.AreEqual(HydrantNozzle.NozzleState.Held, nozzle.State);

            yield return null;
        }

        [UnityTest]
        public IEnumerator WaterSpray_BuildsPressure_AppliesRecoil_And_ExtinguishesFire()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fireRegistry = ctx.Container.Resolve<IFireRegistry>();
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            HydrantNozzle nozzle = Object.FindFirstObjectByType<HydrantNozzle>();
            FireNode targetFire = Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None).First();

            motor.GetComponent<CharacterController>().enabled = false;
            motor.transform.position = targetFire.Position - Vector3.forward * 2.5f + Vector3.up * 0.2f;
            motor.transform.rotation = Quaternion.identity;
            motor.GetComponent<CharacterController>().enabled = true;
            if (motor.CameraPivot != null)
            {
                motor.CameraPivot.localRotation = Quaternion.identity;
            }

            float startTime = Time.time;
            bool sawRecoil = false;
            while (Time.time - startTime < 2.6f && !targetFire.IsExtinguished)
            {
                InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, true));
                InputSystem.Update();
                if (motor.ExternalVelocity.sqrMagnitude > 0.05f)
                {
                    sawRecoil = true;
                }
                yield return new WaitForFixedUpdate();
            }

            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, false));
            InputSystem.Update();

            Assert.IsTrue(sawRecoil, "Spraying water should apply recoil to FirstPersonMotor");
            Assert.Greater(nozzle.CurrentPressure, 0f, "Spraying should build pressure");
            Assert.IsTrue(targetFire.IsExtinguished, "Direct water stream should extinguish FireNode");
            Assert.AreEqual(6, fireRegistry.ActiveFireCount);
        }

        [UnityTest]
        public IEnumerator DropHose_ActivatesRogueThruster_And_GrabRestoresHeldState()
        {
            HydrantNozzle nozzle = Object.FindFirstObjectByType<HydrantNozzle>();
            RogueHoseThruster thruster = nozzle.GetComponent<RogueHoseThruster>();
            HoseInteractor interactor = Object.FindFirstObjectByType<HoseInteractor>();

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.G));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();

            Assert.AreEqual(HydrantNozzle.NozzleState.DroppedRogue, nozzle.State);
            Assert.IsTrue(thruster.IsActive, "Rogue thruster should activate when dropped");
            Assert.IsNull(interactor.HeldNozzle);

            yield return new WaitForSeconds(0.35f);

            thruster.Deactivate();
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            Camera cam = motor.GetComponentInChildren<Camera>();
            nozzle.GetComponent<Rigidbody>().linearVelocity = Vector3.zero;
            nozzle.transform.position = cam.transform.position + cam.transform.forward * 1.6f;
            yield return new WaitForFixedUpdate();

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.E));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();

            Assert.AreEqual(HydrantNozzle.NozzleState.Held, nozzle.State);
            Assert.AreSame(nozzle, interactor.HeldNozzle);
        }

        [UnityTest]
        public IEnumerator Teammate_TumblesOnKnockback_And_RecoversOntoNavMesh()
        {
            TeammatePhysicsHybrid bob = Object.FindFirstObjectByType<TeammatePhysicsHybrid>();
            NavMeshAgent agent = bob.GetComponent<NavMeshAgent>();

            bob.ApplyImpulse(new Vector3(4f, 6f, 3f), bob.transform.position);
            Assert.AreEqual(TeammatePhysicsHybrid.TeammateState.Tumbling, bob.CurrentState);
            Assert.IsFalse(agent.enabled);

            float timeout = Time.time + 5.0f;
            while (bob.CurrentState != TeammatePhysicsHybrid.TeammateState.Walking && Time.time < timeout)
            {
                yield return null;
            }

            Assert.AreEqual(TeammatePhysicsHybrid.TeammateState.Walking, bob.CurrentState);
            Assert.IsTrue(agent.enabled);
            Assert.IsTrue(agent.isOnNavMesh);
        }

        [UnityTest]
        public IEnumerator GasCanister_Explodes_AddsDamage_And_AllFiresWin_And_RestartWorks()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IDamageService damageService = ctx.Container.Resolve<IDamageService>();
            IGameLoopService gameLoop = ctx.Container.Resolve<IGameLoopService>();
            GameHudPresenter hud = Object.FindFirstObjectByType<GameHudPresenter>();

            GasCanisterProp canister = Object.FindFirstObjectByType<GasCanisterProp>();
            canister.IgniteFuse();

            yield return new WaitForSeconds(1.5f);
            Assert.GreaterOrEqual(damageService.TotalDamageDollars, 650, "Gas explosion must record collateral damage");

            FireNode[] fires = Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None);
            foreach (FireNode f in fires)
            {
                WaterHitInfo hit = new WaterHitInfo(f.Position, Vector3.up, Vector3.forward, 5f, 10f, 1f, null);
                f.OnWaterHit(in hit);
            }
            yield return null;

            Assert.IsTrue(gameLoop.HasWon, "Extinguishing all fires must trigger victory");
            Assert.IsNotNull(hud);

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.R));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            yield return null;

            SceneContext newCtx = Object.FindFirstObjectByType<SceneContext>();
            Assert.IsNotNull(newCtx);
            Assert.AreEqual(7, newCtx.Container.Resolve<IFireRegistry>().ActiveFireCount);
            Assert.AreEqual(0, newCtx.Container.Resolve<IDamageService>().TotalDamageDollars);
        }
    }
}
