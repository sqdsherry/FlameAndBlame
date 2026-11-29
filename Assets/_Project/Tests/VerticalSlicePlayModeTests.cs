using System.Collections;
using System.Linq;
using FlameAndBlame.Core;
using FlameAndBlame.Fire;
using FlameAndBlame.Hydrant;
using FlameAndBlame.Player;
using FlameAndBlame.Props;
using FlameAndBlame.Rescue;
using FlameAndBlame.Tools;
using FlameAndBlame.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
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
            IRescueRegistry rescueRegistry = ctx.Container.Resolve<IRescueRegistry>();
            IDamageService damageService = ctx.Container.Resolve<IDamageService>();
            IGameLoopService gameLoop = ctx.Container.Resolve<IGameLoopService>();

            Assert.AreEqual(3, fireRegistry.TotalFireCount);
            Assert.AreEqual(3, fireRegistry.ActiveFireCount);
            Assert.AreEqual(7, rescueRegistry.TotalCount);
            Assert.AreEqual(0, rescueRegistry.RescuedCount);
            Assert.AreEqual(0, damageService.TotalDamageDollars);
            Assert.IsFalse(gameLoop.HasWon);

            IBlameTrackerService blameService = ctx.Container.Resolve<IBlameTrackerService>();
            Assert.IsNotNull(blameService);

            Assert.AreEqual(0, Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsSortMode.None).Length, "No NavMeshAgent should exist in scene");
            Assert.IsNotNull(Object.FindFirstObjectByType<FireAxeTool>(), "FireAxeTool must exist on Player");
            Assert.GreaterOrEqual(Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None).Length, 10, "At least 10 BurnableStructureBlocks must exist in scene");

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
            FireNode targetFire = Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None)
                .FirstOrDefault(f => f.name == "FireNode_1" && f.IsBurning)
                ?? Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None)
                    .FirstOrDefault(f => f.IsBurning && f.Position.y < 1.5f && f.Position.z < 5.0f)
                ?? Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None).First(f => f.IsBurning);

            motor.GetComponent<CharacterController>().enabled = false;
            Vector3 playerPos = targetFire.Position - Vector3.forward * 2.5f + Vector3.up * 0.9f;
            motor.transform.position = playerPos;
            motor.GetComponent<CharacterController>().enabled = true;
            if (motor.CameraPivot != null)
            {
                motor.SetLookDirection(targetFire.Position - motor.CameraPivot.position);
            }

            float startTime = Time.time;
            bool sawRecoil = false;
            Rigidbody parentPropRb = targetFire.GetComponentInParent<Rigidbody>();
            while (Time.time - startTime < 3.5f && !targetFire.IsExtinguished)
            {
                if (parentPropRb != null && !parentPropRb.isKinematic)
                {
                    parentPropRb.linearVelocity = Vector3.zero;
                    parentPropRb.angularVelocity = Vector3.zero;
                }
                if (motor.CameraPivot != null)
                {
                    motor.SetLookDirection(targetFire.Position - motor.CameraPivot.position);
                }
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
            Assert.AreEqual(2, Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None).Count(f => f.IsBurning), "2 starting FireNodes should remain burning");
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
            motor.SetLookDirection(Vector3.forward);
            Rigidbody nozzleRb = nozzle.GetComponent<Rigidbody>();
            nozzleRb.linearVelocity = Vector3.zero;
            nozzleRb.angularVelocity = Vector3.zero;
            Vector3 targetPos = cam.transform.position + cam.transform.forward * 1.6f;
            nozzleRb.position = targetPos;
            nozzle.transform.position = targetPos;
            Physics.SyncTransforms();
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
        public IEnumerator GasCanister_Explodes_AddsDamage_And_AllFiresWin_And_RestartWorks()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IDamageService damageService = ctx.Container.Resolve<IDamageService>();
            IGameLoopService gameLoop = ctx.Container.Resolve<IGameLoopService>();
            IRescueRegistry rescueRegistry = ctx.Container.Resolve<IRescueRegistry>();
            IBlameTrackerService blameService = ctx.Container.Resolve<IBlameTrackerService>();
            SignalBus signalBus = ctx.Container.Resolve<SignalBus>();
            GameHudPresenter hud = Object.FindFirstObjectByType<GameHudPresenter>();
            Text summary = hud.transform.Find("VictoryBanner/VictorySummaryText").GetComponent<Text>();

            int completionCount = 0;
            ShiftReceiptSnapshot receipt = null;
            string firstSummary = null;
            void OnAllCompleted(AllObjectivesCompletedSignal signal)
            {
                completionCount++;
                receipt = signal.Receipt;
                firstSummary = summary.text;
            }
            void OnLastRescue(RescueTargetSavedSignal signal)
            {
                Assert.IsFalse(gameLoop.HasWon, "The shift must stay open during the last rescue callback");
                blameService.RecordIncident(BlameCategory.Property, "Last action damage", 200, signal.WorldPos);
            }
            signalBus.Subscribe<AllObjectivesCompletedSignal>(OnAllCompleted);

            try
            {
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
                Props.BurnableStructureBlock[] burningBlocks = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None);
                foreach (Props.BurnableStructureBlock b in burningBlocks)
                {
                    if (b.IsBurning)
                    {
                        WaterHitInfo hit = new WaterHitInfo(b.Position, Vector3.up, Vector3.forward, 5f, 10f, 1f, null);
                        b.OnWaterHit(in hit);
                    }
                }
                yield return null;

                Assert.IsFalse(gameLoop.HasWon, "Extinguishing fires alone must not win while rescue targets remain");

                EvacuationZonePad pad = Object.FindFirstObjectByType<EvacuationZonePad>();
                Vector3 padPos = pad != null ? pad.transform.position : new Vector3(-1.2f, 0.05f, -13.2f);
                var targets = rescueRegistry.Targets;
                for (int i = 0; i < targets.Count - 1; i++)
                {
                    targets[i].MarkRescued(padPos + new Vector3((i % 3) * 0.7f - 0.7f, 0.04f, (i / 3) * 0.7f - 0.35f));
                }

                int earnedBeforeLast = blameService.TotalEarnedDollars;
                int damageBeforeLast = damageService.TotalDamageDollars;
                IRescueTarget last = targets[targets.Count - 1];
                int lastReward = last.Kind == RescueTargetKind.Cat
                    ? BlameService.CatRescuedRewardDollars : BlameService.PersonRescuedRewardDollars;
                signalBus.Subscribe<RescueTargetSavedSignal>(OnLastRescue);
                last.MarkRescued(padPos);
                yield return WaitForVictory(gameLoop);

                Assert.AreEqual(1, completionCount);
                Assert.AreEqual(7, receipt.Rescued);
                Assert.AreEqual(7, receipt.RescueTotal);
                Assert.AreEqual(0, receipt.ActiveFires);
                Assert.AreEqual(earnedBeforeLast + lastReward, receipt.EarnedDollars);
                Assert.AreEqual(damageBeforeLast + 200, receipt.DamageDollars);
                StringAssert.Contains("7/7 Rescued", firstSummary);
                StringAssert.Contains("Last action damage", firstSummary);
                Assert.IsTrue(summary.gameObject.activeInHierarchy);

                _keyboard.MakeCurrent();
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.R));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.Update();
                yield return null;
                yield return null;

                SceneContext newCtx = Object.FindFirstObjectByType<SceneContext>();
                Assert.IsNotNull(newCtx);
                Assert.AreEqual(3, newCtx.Container.Resolve<IFireRegistry>().ActiveFireCount);
                Assert.AreEqual(7, newCtx.Container.Resolve<IRescueRegistry>().TotalCount);
                Assert.AreEqual(0, newCtx.Container.Resolve<IRescueRegistry>().RescuedCount);
                Assert.AreEqual(0, newCtx.Container.Resolve<IDamageService>().TotalDamageDollars);
                Assert.AreEqual(0, newCtx.Container.Resolve<IBlameTrackerService>().TotalEarnedDollars);
                Assert.IsFalse(newCtx.Container.Resolve<IGameLoopService>().HasWon);
                Assert.IsFalse(newCtx.Container.Resolve<GameHudPresenter>().transform.Find("VictoryBanner").gameObject.activeSelf);
                Assert.AreEqual(1, completionCount, "Reloading the scene must not issue another receipt");
            }
            finally
            {
                signalBus.TryUnsubscribe<AllObjectivesCompletedSignal>(OnAllCompleted);
                signalBus.TryUnsubscribe<RescueTargetSavedSignal>(OnLastRescue);
            }
        }

        [UnityTest]
        public IEnumerator ObjectiveNotifications_RequireRegisteredTargetsAndRealTransitions()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fires = ctx.Container.Resolve<IFireRegistry>();
            IRescueRegistry rescues = ctx.Container.Resolve<IRescueRegistry>();
            IBlameTrackerService blame = ctx.Container.Resolve<IBlameTrackerService>();
            FireNode fire = GameObject.Find("FireNode_2").GetComponent<FireNode>();
            IRescueTarget target = rescues.Targets.First(t => t.Kind == RescueTargetKind.Cat);
            IRescueTarget unregisteredRescue = rescues.Targets.First(t => t.Kind == RescueTargetKind.Adult);
            Vector3 pad = Object.FindFirstObjectByType<EvacuationZonePad>().transform.position;

            fires.NotifyFireStateChanged(fire, extinguishedNow: true);
            fires.Unregister(fire);
            Extinguish(fire);
            fires.Register(fire);
            fires.NotifyFireStateChanged(fire, extinguishedNow: true);
            rescues.NotifyRescued(target);
            rescues.Unregister(unregisteredRescue);
            unregisteredRescue.MarkRescued(pad);
            rescues.Register(unregisteredRescue);
            Assert.AreEqual(0, blame.TotalEarnedDollars);

            fire.Reignite();
            Assert.AreEqual(3, fires.ActiveFireCount);
            Extinguish(fire);
            fires.NotifyFireStateChanged(fire, extinguishedNow: true);
            Assert.AreEqual(2, fires.ActiveFireCount);
            Assert.AreEqual(150, blame.TotalEarnedDollars);

            fire.Reignite();
            Extinguish(fire);
            target.MarkRescued(pad);
            rescues.NotifyRescued(target);
            rescues.Unregister(target);
            rescues.Register(target);
            rescues.NotifyRescued(target);

            Assert.AreEqual(600, blame.TotalEarnedDollars);
            Assert.AreEqual(2, rescues.RescuedCount);
            yield return null;
            Assert.IsFalse(ctx.Container.Resolve<IGameLoopService>().HasWon);
        }

        [UnityTest]
        public IEnumerator LostFire_RecoversAndWaterClosesShiftBeforeDelayedExplosion()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fires = ctx.Container.Resolve<IFireRegistry>();
            IRescueRegistry rescues = ctx.Container.Resolve<IRescueRegistry>();
            IBlameTrackerService blame = ctx.Container.Resolve<IBlameTrackerService>();
            IGameLoopService loop = ctx.Container.Resolve<IGameLoopService>();
            SignalBus signals = ctx.Container.Resolve<SignalBus>();
            GameHudPresenter hud = ctx.Container.Resolve<GameHudPresenter>();
            Text summary = hud.transform.Find("VictoryBanner/VictorySummaryText").GetComponent<Text>();
            Text paycheck = hud.GetComponentsInChildren<Text>().Single(t => t.name == "DamageText");
            FireNode fire = GameObject.Find("FireNode_2").GetComponent<FireNode>();
            Rigidbody kitchenIsland = fire.GetComponentInParent<Rigidbody>();
            Transform host = fire.transform.parent;
            Vector3 scale = fire.transform.lossyScale;
            float intensity = fire.Intensity;
            Vector3 pad = Object.FindFirstObjectByType<EvacuationZonePad>().transform.position;
            GasCanisterProp canister = GameObject.Find("GasCanister_1").GetComponent<GasCanisterProp>();

            foreach (IFireTarget other in fires.Fires)
            {
                if (other.IsBurning && !ReferenceEquals(other, fire))
                {
                    Extinguish(other);
                }
            }
            foreach (IRescueTarget target in rescues.Targets)
            {
                target.MarkRescued(pad);
            }

            kitchenIsland.position += Vector3.right * 0.15f;
            yield return new WaitForFixedUpdate();
            Assert.AreSame(host, fire.transform.parent);

            int earnedBefore = blame.TotalEarnedDollars;
            int damageBefore = blame.TotalDamageDollars;
            kitchenIsland.position = new Vector3(kitchenIsland.position.x, -2172f, kitchenIsland.position.z);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.IsNull(fire.transform.parent);
            Assert.AreEqual(new Vector3(-2f, 1.2f, -15.5f), fire.Position);
            Assert.That(Vector3.Distance(scale, fire.transform.lossyScale), Is.LessThan(0.001f));
            Assert.AreEqual(FireNodeState.Burning, fire.State);
            Assert.AreEqual(intensity, fire.Intensity);
            Assert.AreEqual(GameLayers.Fire, fire.gameObject.layer);
            Assert.IsTrue(fire.GetComponentInChildren<Light>().enabled);
            CollectionAssert.Contains(fires.Fires, fire);
            Assert.AreEqual(1, fires.ActiveFireCount);
            Assert.AreEqual(7, rescues.RescuedCount);
            Assert.IsFalse(loop.HasWon);
            Assert.AreEqual(earnedBefore, blame.TotalEarnedDollars);

            int completionCount = 0;
            bool exploded = false;
            ShiftReceiptSnapshot receipt = null;
            string firstSummary = null;
            void OnCompleted(AllObjectivesCompletedSignal signal)
            {
                completionCount++;
                receipt = signal.Receipt;
                firstSummary = summary.text;
            }
            void OnLastExtinguish(FireExtinguishedOneSignal signal)
            {
                Assert.IsFalse(loop.HasWon);
                blame.RecordIncident(BlameCategory.Property, "Damage on last spray", 75, signal.WorldPos);
                canister.IgniteFuse();
            }
            void OnExplosion(GasExplosionSignal _) => exploded = true;

            signals.Subscribe<AllObjectivesCompletedSignal>(OnCompleted);
            signals.Subscribe<FireExtinguishedOneSignal>(OnLastExtinguish);
            signals.Subscribe<GasExplosionSignal>(OnExplosion);
            try
            {
                FirstPersonMotor motor = ctx.Container.Resolve<FirstPersonMotor>();
                CharacterController controller = motor.GetComponent<CharacterController>();
                controller.enabled = false;
                motor.transform.position = new Vector3(fire.Position.x, 0.1f, -17.6f);
                controller.enabled = true;

                _mouse.MakeCurrent();
                InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, true));
                float deadline = Time.time + 3.5f;
                while (fire.IsBurning && Time.time < deadline)
                {
                    motor.SetLookDirection(fire.Position - motor.CameraPivot.position);
                    yield return new WaitForFixedUpdate();
                }
                InputSystem.QueueStateEvent(_mouse, new MouseState());
                Assert.IsFalse(fire.IsBurning, "The player must be able to extinguish the recovered fire with LMB");
                yield return WaitForVictory(loop);

                Assert.IsFalse(exploded, "The canister fuse must still be running when the shift closes");
                Assert.AreEqual(1, completionCount);
                Assert.AreEqual(0, fires.ActiveFireCount);
                Assert.AreEqual(0, receipt.ActiveFires);
                Assert.AreEqual(earnedBefore + 150, receipt.EarnedDollars);
                Assert.AreEqual(damageBefore + 75, receipt.DamageDollars);
                Assert.AreEqual(receipt.EarnedDollars - receipt.DamageDollars, receipt.PaycheckDollars);
                StringAssert.Contains("7/7 Rescued", firstSummary);
                StringAssert.Contains("Damage on last spray", firstSummary);
                int incidentCount = blame.RecentIncidents.Count;
                string finalPaycheck = paycheck.text;

                signals.TryUnsubscribe<FireExtinguishedOneSignal>(OnLastExtinguish);
                fire.Reignite();
                Extinguish(fire);
                deadline = Time.time + 2.5f;
                while (!exploded && Time.time < deadline)
                {
                    yield return new WaitForFixedUpdate();
                }
                Assert.IsTrue(exploded, "The late explosion must still execute");
                Assert.AreEqual(1, completionCount);
                Assert.AreEqual(receipt.EarnedDollars, blame.TotalEarnedDollars);
                Assert.AreEqual(receipt.DamageDollars, blame.TotalDamageDollars);
                Assert.AreEqual(incidentCount, blame.RecentIncidents.Count);
                Assert.AreEqual(firstSummary, summary.text);
                Assert.AreEqual(finalPaycheck, paycheck.text);
                Assert.IsFalse(receipt.Incidents.Any(i => i.Category == BlameCategory.Explosion));
            }
            finally
            {
                signals.TryUnsubscribe<AllObjectivesCompletedSignal>(OnCompleted);
                signals.TryUnsubscribe<FireExtinguishedOneSignal>(OnLastExtinguish);
                signals.TryUnsubscribe<GasExplosionSignal>(OnExplosion);
            }
        }

        [UnityTest]
        public IEnumerator LostDormantSocket_RecoversWithoutIgnitingAndCanBurnLater()
        {
            Assert.IsFalse(GameLayers.IsValidFirePose(new Vector3(float.NaN, 1f, 0f), Quaternion.identity));
            Assert.IsFalse(GameLayers.IsValidFirePose(Vector3.zero, new Quaternion(0f, float.NaN, 0f, 1f)));
            Assert.IsFalse(GameLayers.IsValidFirePose(Vector3.up * (GameLayers.FireMaxY + 1f), Quaternion.identity));

            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fires = ctx.Container.Resolve<IFireRegistry>();
            int active = fires.ActiveFireCount;
            for (int i = 0; i < 7; i++)
            {
                float recoveryX = i == 6 ? 12.5f : -5f + i * 3f;
                Vector3 point = new Vector3(recoveryX, 1.2f, -15.5f);
                Assert.IsFalse(Physics.CheckSphere(point, 1.05f, GameLayers.SolidWaterMask, QueryTriggerInteraction.Ignore));
                Vector3 approach = new Vector3(recoveryX, 1.2f, -17.6f);
                Assert.IsFalse(Physics.Linecast(approach, point, GameLayers.SolidWaterMask, QueryTriggerInteraction.Ignore));
                Assert.IsTrue(Physics.Raycast(approach, Vector3.down, out RaycastHit hit, 2f, GameLayers.EnvironmentMask));
                Assert.AreEqual("YardGround", hit.collider.name);
            }

            FireNode socket = GameObject.Find("DormantFireSocket_1").GetComponent<FireNode>();
            Rigidbody host = socket.GetComponentInParent<Rigidbody>();
            host.position += Vector3.right * (2f * GameLayers.PlayableMaxX);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.IsNull(socket.transform.parent);
            Assert.AreEqual(new Vector3(4f, 1.2f, -15.5f), socket.Position);
            Assert.AreEqual(FireNodeState.Dormant, socket.State);
            Assert.IsFalse(socket.HasEverBurned);
            Assert.AreEqual(active, fires.ActiveFireCount);
            socket.ApplyHeat(1f, socket.Position);
            Assert.AreEqual(FireNodeState.Burning, socket.State);
            Assert.AreEqual(active + 1, fires.ActiveFireCount);
        }

        private static IEnumerator WaitForVictory(IGameLoopService loop)
        {
            float deadline = Time.time + 2f;
            while (!loop.HasWon && Time.time < deadline)
            {
                yield return null;
            }
            Assert.IsTrue(loop.HasWon);
        }

        private static void Extinguish(IFireTarget fire)
        {
            var hit = new WaterHitInfo(fire.Position, Vector3.up, Vector3.forward, 5f, 10f, 1f, null);
            ((IWaterInteractable)fire).OnWaterHit(in hit);
        }

        [UnityTest]
        public IEnumerator Trampoline_BouncesPlayer_And_Teammate()
        {
            TrampolineBouncePad trampoline = Object.FindFirstObjectByType<TrampolineBouncePad>();
            Assert.IsNotNull(trampoline, "TrampolineBouncePad must exist in MainGameScene");

            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            CharacterController cc = motor.GetComponent<CharacterController>();
            cc.enabled = false;
            motor.transform.position = trampoline.transform.position + Vector3.up * 1.45f;
            cc.enabled = true;

            float maxPlayerY = motor.transform.position.y;
            float maxExternalY = 0f;
            float timeout = Time.time + 1.5f;
            while (Time.time < timeout)
            {
                maxPlayerY = Mathf.Max(maxPlayerY, motor.transform.position.y);
                maxExternalY = Mathf.Max(maxExternalY, motor.ExternalVelocity.y);
                if (maxExternalY >= 13.5f && maxPlayerY >= 3.6f)
                {
                    break;
                }
                yield return new WaitForFixedUpdate();
            }

            Assert.GreaterOrEqual(maxExternalY, 13.5f, "Trampoline must launch player upward via LaunchExternal");
            Assert.GreaterOrEqual(maxPlayerY, 3.6f, "Trampoline bounce must carry player toward 2nd-floor height");
        }

        [UnityTest]
        public IEnumerator BreakableFloorSection_BreaksOnWater_CarvesNavMesh_And_AddsDamage()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IDamageService damageService = ctx.Container.Resolve<IDamageService>();
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();

            Props.BurnableStructureBlock section = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(s => s.name == "BreakableBridge_Atrium");
            Assert.IsNotNull(section, "BreakableBridge_Atrium must exist in MainGameScene");
            Assert.IsFalse(section.IsCollapsed);

            // Stand on solid 2nd-floor slab south of BreakableFloor_Bridge and look down at it
            CharacterController cc = motor.GetComponent<CharacterController>();
            cc.enabled = false;
            motor.transform.position = new Vector3(0f, 4.95f, -0.8f);
            motor.transform.rotation = Quaternion.identity;
            cc.enabled = true;

            // Pitch camera down ~28 deg toward BreakableFloor_Bridge (0, 3.9, 2.4)
            float pitchTimeout = Time.time + 1.0f;
            while (Time.time < pitchTimeout)
            {
                float curPitch = motor.CameraPivot.localEulerAngles.x;
                if (curPitch >= 25f && curPitch < 90f)
                {
                    break;
                }
                InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2(0f, -80f) });
                yield return null;
            }
            InputSystem.QueueStateEvent(_mouse, new MouseState());
            yield return null;

            int initialDamage = damageService.TotalDamageDollars;
            float timeout = Time.time + 3.0f;
            while (Time.time < timeout && !section.IsCollapsed)
            {
                InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, true));
                InputSystem.Update();
                yield return new WaitForFixedUpdate();
            }

            InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, false));
            InputSystem.Update();
            yield return null;

            Assert.IsTrue(section.IsCollapsed, "Continuous water jet must break BreakableBridge_Atrium");
            Assert.GreaterOrEqual(damageService.TotalDamageDollars, initialDamage + 380, "Floor breach must record dollar damage");
        }

        [UnityTest]
        public IEnumerator HydroJump_ReachesSecondFloorHeight_WithoutFallDamage()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IDamageService damageService = ctx.Container.Resolve<IDamageService>();
            SignalBus signalBus = ctx.Container.Resolve<SignalBus>();
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();

            bool sawHardLanding = false;
            void OnLanded(PlayerLandedSignal sig) => sawHardLanding = true;
            signalBus.Subscribe<PlayerLandedSignal>(OnLanded);

            try
            {
                CharacterController cc = motor.GetComponent<CharacterController>();
                cc.enabled = false;
                motor.transform.position = new Vector3(0f, 1.0f, -10.5f);
                motor.transform.rotation = Quaternion.identity;
                cc.enabled = true;

                // Wait for grounded settle
                for (int i = 0; i < 6; i++)
                {
                    yield return new WaitForFixedUpdate();
                }

                // Aim straight down (+85 deg pitch)
                float pitchTimeout = Time.time + 1.0f;
                while (Time.time < pitchTimeout)
                {
                    float curPitch = motor.CameraPivot.localEulerAngles.x;
                    if (curPitch >= 80f && curPitch < 90f)
                    {
                        break;
                    }
                    InputSystem.QueueStateEvent(_mouse, new MouseState { delta = new Vector2(0f, -180f) });
                    yield return null;
                }
                InputSystem.QueueStateEvent(_mouse, new MouseState());
                yield return null;

                // Jump + hold LMB downward for Hydro-Jump
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                yield return new WaitForFixedUpdate();
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.Update();

                float maxY = motor.transform.position.y;
                float startTime = Time.time;
                while (Time.time - startTime < 1.35f)
                {
                    InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, true));
                    InputSystem.Update();
                    maxY = Mathf.Max(maxY, motor.transform.position.y);
                    yield return new WaitForFixedUpdate();
                }

                InputSystem.QueueStateEvent(_mouse, new MouseState().WithButton(MouseButton.Left, false));
                InputSystem.Update();

                Assert.GreaterOrEqual(maxY, 3.8f, "Hydro-Jump must lift player to 2nd-floor height (>= 3.8m)");

                // Fall back to ground and verify zero fall damage + hard landing juice signal
                float fallTimeout = Time.time + 3.0f;
                while (!motor.IsGrounded && Time.time < fallTimeout)
                {
                    yield return new WaitForFixedUpdate();
                }

                Assert.IsTrue(motor.IsGrounded, "Player should land cleanly on yard ground");
                Assert.IsTrue(sawHardLanding, "Hard landing from 2nd-floor height should fire PlayerLandedSignal");
                Assert.AreEqual(0, damageService.TotalDamageDollars, "Falling from height must not cause any HP/damage penalty");
            }
            finally
            {
                signalBus.TryUnsubscribe<PlayerLandedSignal>(OnLanded);
            }
        }

        [UnityTest]
        public IEnumerator RescueTarget_GrabThrow_And_Evacuate_UpdatesCounterAndWins()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IRescueRegistry rescueRegistry = ctx.Container.Resolve<IRescueRegistry>();
            IFireRegistry fireRegistry = ctx.Container.Resolve<IFireRegistry>();
            IGameLoopService loop = ctx.Container.Resolve<IGameLoopService>();
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            PlayerInteractionController interaction = Object.FindFirstObjectByType<PlayerInteractionController>();
            EvacuationZonePad pad = Object.FindFirstObjectByType<EvacuationZonePad>();

            RescueTarget cat = Object.FindObjectsByType<RescueTarget>(FindObjectsSortMode.None)
                .FirstOrDefault(r => r.Kind == RescueTargetKind.Cat);
            Assert.IsNotNull(cat, "At least one Cat RescueTarget must exist");
            Assert.IsNotNull(pad, "EvacuationZonePad must exist");
            foreach (IFireTarget fire in fireRegistry.Fires)
            {
                if (fire.IsBurning)
                {
                    Extinguish(fire);
                }
            }
            foreach (IRescueTarget target in rescueRegistry.Targets)
            {
                if (!ReferenceEquals(target, cat))
                {
                    target.MarkRescued(pad.transform.position);
                }
            }

            // Stand on solid 2nd-floor slab on the house side and look at cat's center
            CharacterController cc = motor.GetComponent<CharacterController>();
            cc.enabled = false;
            motor.transform.position = cat.transform.position + Vector3.forward * 1.2f + Vector3.up * 0.95f;
            cc.enabled = true;
            if (motor.CameraPivot != null)
            {
                motor.SetLookDirection(cat.CenterPosition - motor.CameraPivot.position);
            }
            yield return new WaitForFixedUpdate();

            // Press E to carry
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.E));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();

            Assert.IsTrue(interaction.HasCarriedTarget, "Pressing [E] looking at RescueTarget should pick it up");
            Assert.IsTrue(cat.IsCarried, "RescueTarget must enter Carried state");

            // Move beside EvacuationZonePad, aim toward pad center, and press E to throw into pad
            cc.enabled = false;
            motor.transform.position = pad.transform.position + Vector3.forward * 1.8f + Vector3.up * 1.0f;
            cc.enabled = true;
            Vector3 toPad = (pad.transform.position + Vector3.up * 0.35f) - (motor.CameraPivot != null ? motor.CameraPivot.position : motor.transform.position);
            motor.SetLookDirection(toPad);
            yield return new WaitForFixedUpdate();

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.E));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();

            Assert.IsFalse(interaction.HasCarriedTarget, "Pressing [E] while carrying should throw RescueTarget");
            Assert.IsFalse(cat.IsCarried);

            float timeout = Time.time + 2.5f;
            while (!cat.IsRescued && Time.time < timeout)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(cat.IsRescued, "Throwing RescueTarget onto EvacuationZonePad must mark it Rescued");
            Assert.AreEqual(7, rescueRegistry.RescuedCount);
            yield return WaitForVictory(loop);
            GameHudPresenter hud = ctx.Container.Resolve<GameHudPresenter>();
            Text summary = hud.transform.Find("VictoryBanner/VictorySummaryText").GetComponent<Text>();
            StringAssert.Contains("7/7 Rescued", summary.text);
        }

        [UnityTest]
        public IEnumerator RescueTarget_RagdollTumble_And_TrampolineBounce_Stable()
        {
            TrampolineBouncePad trampoline = Object.FindFirstObjectByType<TrampolineBouncePad>();
            Assert.IsNotNull(trampoline);

            RescueTarget child = Object.FindObjectsByType<RescueTarget>(FindObjectsSortMode.None)
                .FirstOrDefault(r => r.Kind == RescueTargetKind.Child);
            Assert.IsNotNull(child);

            WaterHitInfo hit = new WaterHitInfo(child.CenterPosition, Vector3.back, Vector3.forward, 1f, 10f, 0.02f, null);
            child.OnWaterHit(in hit);
            Assert.AreEqual(RescueTarget.RescueState.RagdollTumbling, child.State);
            Assert.IsTrue(child.RagdollRig.IsRagdollActive);

            // Reset root/ragdoll cleanly above trampoline and trigger bounce
            child.RagdollRig.SetRagdollActive(false, Vector3.zero);
            child.transform.position = trampoline.transform.position + Vector3.up * 0.75f;
            yield return new WaitForFixedUpdate();

            child.LaunchFromTrampoline(Vector3.up * 12.5f);
            yield return new WaitForFixedUpdate();

            float upVel = child.RagdollRig.TorsoVelocity.y;
            Assert.Greater(upVel, 4.0f, "Trampoline launch must propel RescueTarget ragdoll upward");

            yield return new WaitForSeconds(1.2f);

            Vector3 torsoPos = child.RagdollRig.TorsoWorldPosition;
            Assert.IsTrue(float.IsFinite(torsoPos.x) && float.IsFinite(torsoPos.y) && float.IsFinite(torsoPos.z), "Ragdoll position must remain finite");
            Assert.Greater(torsoPos.y, -1.0f, "Ragdoll must not tunnel below world floor");
        }

        [UnityTest]
        public IEnumerator RepoHighlight_ActivatesInFrustumLineOfSight()
        {
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            RescueTarget adult = Object.FindObjectsByType<RescueTarget>(FindObjectsSortMode.None)
                .FirstOrDefault(r => r.Kind == RescueTargetKind.Adult && r.transform.position.y < 1.5f);
            Assert.IsNotNull(adult, "Floor 1 Adult RescueTarget must exist");

            CharacterController cc = motor.GetComponent<CharacterController>();
            cc.enabled = false;
            Vector3 viewPos = adult.transform.position + Vector3.right * 3.8f + Vector3.up * 1.0f;
            motor.transform.position = viewPos;
            cc.enabled = true;
            Vector3 lookOrigin = motor.CameraPivot != null ? motor.CameraPivot.position : (viewPos + Vector3.up * 0.65f);
            motor.SetLookDirection(adult.CenterPosition - lookOrigin);

            float timeout = Time.time + 0.6f;
            while (Time.time < timeout && adult.HighlightWeight <= 0.5f)
            {
                yield return null;
            }

            Assert.Greater(adult.HighlightWeight, 0.5f, "RescueTarget in clear frustum line of sight must activate R.E.P.O. highlight");
        }

        [UnityTest]
        public IEnumerator ToolSwitch_1_2_SwapsBetweenHoseAndAxe_And_AxeChopsBarricade()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IBlameTrackerService blameService = ctx.Container.Resolve<IBlameTrackerService>();
            PlayerToolSwitcher switcher = Object.FindFirstObjectByType<PlayerToolSwitcher>();
            HydrantNozzle nozzle = Object.FindFirstObjectByType<HydrantNozzle>();
            FireAxeTool axe = Object.FindFirstObjectByType<FireAxeTool>();
            Props.BurnableStructureBlock barricade = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.Kind == Props.StructureBlockKind.Barricade || b.Kind == Props.StructureBlockKind.WoodenDoor);

            Assert.IsNotNull(switcher);
            Assert.IsNotNull(nozzle);
            Assert.IsNotNull(axe);
            Assert.IsNotNull(barricade);

            // Water does not break intact barricade/door
            barricade.OnWaterHit(new WaterHitInfo(barricade.transform.position, Vector3.back, Vector3.forward, 50f, 10f, 0.2f, switcher.gameObject));
            Assert.IsFalse(barricade.IsCollapsed);

            // Switch to Axe (2)
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Digit2));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;

            Assert.AreEqual(1, switcher.ActiveSlot);
            Assert.IsTrue(nozzle.IsStowed);
            Assert.IsTrue(axe.IsEquipped);

            // Chop barricade
            barricade.OnAxeChop(barricade.transform.position, Vector3.forward, 120f, switcher.gameObject);
            Assert.IsTrue(barricade.IsCollapsed);
            Assert.GreaterOrEqual(blameService.TotalDamageDollars, 180);

            // Switch back to Hose (1)
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Digit1));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;

            Assert.AreEqual(0, switcher.ActiveSlot);
            Assert.IsFalse(nozzle.IsStowed);
            Assert.IsFalse(axe.IsEquipped);
        }

        [UnityTest]
        public IEnumerator BlameService_RecordsSpecificIncidents_And_BuildsAggregatedReceipt()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IBlameTrackerService blameService = ctx.Container.Resolve<IBlameTrackerService>();

            blameService.RecordIncident(BlameCategory.Barricade, "Chopped Barricade", 180, Vector3.zero);
            blameService.RecordIncident(BlameCategory.Barricade, "Chopped Barricade", 180, Vector3.zero);
            blameService.RecordIncident(BlameCategory.StyleBonus, "Launched Whiskers for Style!", 0, Vector3.zero);

            var receipt = new System.Collections.Generic.List<BlameIncident>();
            blameService.BuildAggregatedReceipt(receipt);

            Assert.AreEqual(360, blameService.TotalDamageDollars);
            Assert.AreEqual(2, receipt.Count);
            Assert.AreEqual("Chopped Barricade", receipt[0].Description);
            Assert.AreEqual(2, receipt[0].Count);
            Assert.AreEqual(360, receipt[0].CostDollars);
            yield return null;
        }

        [UnityTest]
        public IEnumerator InteractionRaycast_BlockedByWall_And_OutOfBoundsRespawnsSafely()
        {
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            PlayerInteractionController interact = Object.FindFirstObjectByType<PlayerInteractionController>();
            RescueTarget target = Object.FindFirstObjectByType<RescueTarget>();
            Assert.IsNotNull(target);

            // Place a wall between player camera and RescueTarget
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = GameLayers.Environment;
            wall.transform.position = motor.CameraPivot.position + motor.CameraPivot.forward * 1.0f;
            wall.transform.localScale = new Vector3(4f, 4f, 0.4f);

            target.transform.position = motor.CameraPivot.position + motor.CameraPivot.forward * 2.0f;
            Physics.SyncTransforms();

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.E));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;

            Assert.IsFalse(target.IsCarried, "Player must NOT pick up RescueTarget through an Environment wall");
            Object.Destroy(wall);

            // Test out-of-bounds respawn
            CharacterController cc = motor.GetComponent<CharacterController>();
            cc.enabled = false;
            motor.transform.position = new Vector3(0f, -8f, 0f);
            cc.enabled = true;

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.Greater(motor.transform.position.y, 0f, "Out-of-bounds player must respawn safely above ground");
        }

        [UnityTest]
        public IEnumerator BurnableStructureBlock_ThreeStages_IntactToCharredToCollapsed_And_AutoCleanupDebris()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IBlameTrackerService blameService = ctx.Container.Resolve<IBlameTrackerService>();
            Props.BurnableStructureBlock wall = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.Kind == Props.StructureBlockKind.PartitionWall);
            Assert.IsNotNull(wall, "PartitionWall BurnableStructureBlock must exist");
            Assert.AreEqual(Props.StructureState.Intact, wall.State);
            Assert.IsFalse(wall.WaterCanBreakIntact, "PartitionWall must not break from water while Intact");

            wall.OnWaterHit(new WaterHitInfo(wall.transform.position, Vector3.back, Vector3.forward, 50f, 10f, 0.5f, null));
            Assert.AreEqual(Props.StructureState.Intact, wall.State, "Water must not break Intact PartitionWall");

            int initialDamage = blameService.TotalDamageDollars;
            wall.ApplyHeat(1.2f, wall.transform.position);
            yield return null;

            Assert.IsTrue(wall.IsBurning, "Heating >= 1.0 must ignite block");
            Assert.AreEqual(Props.StructureState.Intact, wall.State, "Freshly ignited block must remain Intact until burn-through");

            // Water extinguishes fresh fire without breaking the Intact wall even with continued spray
            wall.OnWaterHit(new WaterHitInfo(wall.Position, Vector3.back, Vector3.forward, 100f, 10f, 0.5f, null));
            wall.OnWaterHit(new WaterHitInfo(wall.Position, Vector3.back, Vector3.forward, 100f, 10f, 0.8f, null));
            Assert.IsFalse(wall.IsBurning, "Water must extinguish fresh fire");
            Assert.AreEqual(Props.StructureState.Intact, wall.State, "Water must NOT break Intact wall after extinguishing fresh fire");

            wall.AdvanceBurnThrough(1.0f);
            yield return null;

            Assert.AreEqual(Props.StructureState.CharredFragile, wall.State, "Full burn-through must transition to CharredFragile");

            wall.ApplyImpactDamage(6.0f);
            yield return null;

            Assert.AreEqual(Props.StructureState.Collapsed, wall.State, "Impact > 4.5f on CharredFragile must collapse block");
            Assert.Greater(blameService.TotalDamageDollars, initialDamage, "Collapse must record Blame damage");

            int debrisCount = 0;
            foreach (Transform child in wall.transform)
            {
                if (child.name.StartsWith("Debris_"))
                {
                    debrisCount++;
                }
            }
            Assert.That(debrisCount, Is.InRange(3, 4), "BurnableStructureBlock should have 3-4 debris pieces");
        }

        [UnityTest]
        public IEnumerator ControlledFireSpread_HeatsDormantSocket_WaterCoolsIt_And_RespectsMaxActiveCap()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fireRegistry = ctx.Container.Resolve<IFireRegistry>();
            FireConfig fireConfig = ctx.Container.Resolve<FireConfig>();

            Fire.FireNode dormant = Object.FindObjectsByType<Fire.FireNode>(FindObjectsSortMode.None)
                .FirstOrDefault(f => f.State == Fire.FireNodeState.Dormant);
            Assert.IsNotNull(dormant, "At least one Dormant FireNode socket must exist");
            Assert.IsTrue(dormant.IsExtinguished, "Dormant socket must not block victory");

            dormant.ApplyHeat(0.5f, dormant.transform.position + Vector3.right);
            yield return null;
            Assert.AreEqual(Fire.FireNodeState.HeatingUp, dormant.State, "Heat must move Dormant socket to HeatingUp");

            dormant.OnWaterHit(new WaterHitInfo(dormant.transform.position, Vector3.up, Vector3.down, 40f, 5f, 1.0f, null));
            yield return null;
            Assert.AreEqual(Fire.FireNodeState.Dormant, dormant.State, "Water must cool HeatingUp socket back to Dormant");

            // Extinguished fire must have immunity against immediate re-ignition
            Fire.FireNode burning = Object.FindObjectsByType<Fire.FireNode>(FindObjectsSortMode.None)
                .FirstOrDefault(f => f.State == Fire.FireNodeState.Burning);
            Assert.IsNotNull(burning);
            burning.OnWaterHit(new WaterHitInfo(burning.transform.position, Vector3.up, Vector3.down, 100f, 5f, 1.0f, null));
            yield return null;
            Assert.AreEqual(Fire.FireNodeState.Extinguished, burning.State);

            burning.ApplyHeat(2.0f, burning.transform.position + Vector3.right);
            yield return null;
            Assert.AreEqual(Fire.FireNodeState.Extinguished, burning.State, "Extinguished fire must ignore heat during immunity window");

            Assert.LessOrEqual(fireRegistry.ActiveFireCount, fireConfig.maxActiveFires, "Active fires must respect maxActiveFires cap");

            // Ignite dormant sockets until we reach maxActiveFires, then verify next dormant socket cannot ignite
            Fire.FireNode[] allNodes = Object.FindObjectsByType<Fire.FireNode>(FindObjectsSortMode.None);
            foreach (Fire.FireNode node in allNodes)
            {
                if (fireRegistry.ActiveFireCount >= fireConfig.maxActiveFires)
                {
                    break;
                }
                if (node.State == Fire.FireNodeState.Dormant)
                {
                    node.ApplyHeat(2.0f, node.transform.position + Vector3.right);
                }
            }
            yield return null;

            Fire.FireNode extraDormant = allNodes.FirstOrDefault(n => n.State == Fire.FireNodeState.Dormant || n.State == Fire.FireNodeState.HeatingUp);
            if (extraDormant != null && fireRegistry.ActiveFireCount >= fireConfig.maxActiveFires)
            {
                extraDormant.ApplyHeat(2.0f, extraDormant.transform.position + Vector3.right);
                yield return null;
                Assert.AreNotEqual(Fire.FireNodeState.Burning, extraDormant.State, "Socket must NOT ignite when maxActiveFires cap is reached");
            }
        }

        [UnityTest]
        public IEnumerator ExpandedHouse_RescueTargetsHiddenInRooms_And_NorthRoomsInsidePlayableBounds()
        {
            FirstPersonMotor motor = Object.FindFirstObjectByType<FirstPersonMotor>();
            RescueTarget[] targets = Object.FindObjectsByType<RescueTarget>(FindObjectsSortMode.None);
            Assert.AreEqual(7, targets.Length, "Expanded house must have 7 RescueTargets");

            CharacterController cc = motor.GetComponent<CharacterController>();
            cc.enabled = false;
            motor.transform.position = new Vector3(1.5f, 4.9f, 15.0f);
            cc.enabled = true;

            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.Greater(motor.transform.position.z, 12.0f, "Player at Z=+15 in north rooms must NOT trigger out-of-bounds respawn");
        }

        [UnityTest]
        public IEnumerator BurnableStructureBlock_ChainFireSpread_HeatsAndIgnitesNeighbor_RespectingMaxCap()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fireRegistry = ctx.Container.Resolve<IFireRegistry>();
            FireConfig fireConfig = ctx.Container.Resolve<FireConfig>();

            Props.BurnableStructureBlock sourceBlock = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.name == "Floor2_North_1");
            Props.BurnableStructureBlock neighborBlock = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.name == "Floor2_North_2");

            Assert.IsNotNull(sourceBlock, "Floor2_North_1 must exist in MainGameScene");
            Assert.IsNotNull(neighborBlock, "Floor2_North_2 must exist in MainGameScene");

            // Extinguish unrelated starting FireNodes so maxActiveFires cap doesn't starve the chain test pair
            foreach (FireNode f in Object.FindObjectsByType<FireNode>(FindObjectsSortMode.None))
            {
                if (f.IsBurning)
                {
                    WaterHitInfo hit = new WaterHitInfo(f.Position, Vector3.up, Vector3.forward, 5f, 10f, 1f, null);
                    f.OnWaterHit(in hit);
                }
            }
            yield return null;

            int initialActive = fireRegistry.ActiveFireCount;
            sourceBlock.ApplyHeat(1.2f, sourceBlock.Position);
            yield return null;

            Assert.IsTrue(sourceBlock.IsBurning, "Heated block must ignite");
            Assert.Greater(fireRegistry.ActiveFireCount, initialActive, "Ignited block must increase ActiveFireCount");

            float timeout = Time.time + 14.5f;
            while (Time.time < timeout && !neighborBlock.IsBurning)
            {
                yield return new WaitForSeconds(0.25f);
            }

            Assert.Greater(neighborBlock.Heat01, 0.4f, "Burning block must transfer heat to neighbor block");
            Assert.IsTrue(neighborBlock.IsBurning, "Neighbor block must ignite via chain fire spread");
            Assert.LessOrEqual(fireRegistry.ActiveFireCount, fireConfig.maxActiveFires, "Chain fire spread must respect maxActiveFires");
        }

        [UnityTest]
        public IEnumerator BurnableStructureBlock_AxeFirebreak_ExtinguishesOnCollapse_And_WaterExtinguishesWithoutBreakingWall()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IFireRegistry fireRegistry = ctx.Container.Resolve<IFireRegistry>();

            Props.BurnableStructureBlock wallA = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.name == "Wall_1F_KitchenNorth_S");
            Props.BurnableStructureBlock wallB = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.name == "Wall_1F_KitchenSouth_S");

            Assert.IsNotNull(wallA, "Wall_1F_KitchenSouth_S must exist");
            Assert.IsNotNull(wallB, "Wall_1F_KitchenSouth_N must exist");

            // 1. Ignite wallA, then extinguish with water -> flame stops, wall stays intact/charred (not collapsed)
            wallA.ApplyHeat(1.2f, wallA.Position);
            yield return null;
            Assert.IsTrue(wallA.IsBurning);
            int activeWhileA = fireRegistry.ActiveFireCount;

            wallA.OnWaterHit(new WaterHitInfo(wallA.Position, Vector3.back, Vector3.forward, 100f, 5f, 0.5f, null));
            yield return null;

            Assert.IsFalse(wallA.IsBurning, "Water must extinguish burning wall");
            Assert.IsFalse(wallA.IsCollapsed, "Extinguishing burning wall must NOT collapse it on the same hit");
            Assert.AreEqual(activeWhileA - 1, fireRegistry.ActiveFireCount, "Extinguishing wall must decrement ActiveFireCount");

            // 2. Ignite wallB, burn through, then chop with axe -> 1-hit collapse drops burning ember pile onto floor, extinguishable by water
            wallB.ApplyHeat(1.2f, wallB.Position);
            wallB.AdvanceBurnThrough(1.0f);
            yield return null;
            Assert.IsTrue(wallB.IsBurning);
            int activeWhileB = fireRegistry.ActiveFireCount;

            wallB.OnAxeChop(wallB.Position, Vector3.forward, 25f, null);
            yield return null;

            Assert.AreEqual(Props.StructureState.Collapsed, wallB.State, "1 axe chop must collapse CharredFragile block");
            Assert.IsTrue(wallB.IsBurning, "Collapsed burning wall must drop burning ember pile onto floor");
            Assert.Less(wallB.Position.y, 1.0f, "Fallen ember pile must rest on floor");

            wallB.OnWaterHit(new WaterHitInfo(wallB.Position, Vector3.up, Vector3.down, 100f, 5f, 0.5f, null));
            yield return null;
            Assert.IsFalse(wallB.IsBurning, "Water must extinguish fallen ember pile");
            Assert.AreEqual(activeWhileB - 1, fireRegistry.ActiveFireCount, "Extinguishing fallen ember pile must decrement ActiveFireCount");

            // 3. Ignite 2nd-floor panel, burn through, and collapse via impact -> drops burning ember pile onto 1F floor, extinguishable by water
            Props.BurnableStructureBlock floorPanel = Object.FindObjectsByType<Props.BurnableStructureBlock>(FindObjectsSortMode.None)
                .FirstOrDefault(b => b.name == "Floor2_South_1");
            Assert.IsNotNull(floorPanel, "Floor2_South_1 must exist");
            floorPanel.ApplyHeat(1.2f, floorPanel.Position);
            floorPanel.AdvanceBurnThrough(1.0f);
            yield return null;
            Assert.IsTrue(floorPanel.IsBurning);

            floorPanel.ApplyImpactDamage(6.0f);
            yield return null;
            Assert.AreEqual(Props.StructureState.Collapsed, floorPanel.State);
            Assert.IsTrue(floorPanel.IsBurning, "Collapsed burning floor panel must drop burning ember pile onto floor");
            Assert.Less(floorPanel.Position.y, 1.0f, "Fallen ember pile must raycast down to 1F floor level");

            Transform emberTransform = floorPanel.transform.Find("FallenEmberPile");
            Assert.IsNotNull(emberTransform, "FallenEmberPile child must exist");
            Assert.AreEqual(GameLayers.Fire, emberTransform.gameObject.layer, "FallenEmberPile must be on GameLayers.Fire so water stream hits it");

            int activeBeforeWater = fireRegistry.ActiveFireCount;
            floorPanel.OnWaterHit(new WaterHitInfo(floorPanel.Position, Vector3.up, Vector3.down, 100f, 5f, 0.5f, null));
            yield return null;
            Assert.IsFalse(floorPanel.IsBurning, "Water must extinguish fallen ember pile on floor");
            Assert.IsTrue(floorPanel.IsExtinguished, "Fallen ember pile must reach IsExtinguished == true");
            Assert.AreEqual(activeBeforeWater - 1, fireRegistry.ActiveFireCount);
        }

        [UnityTest]
        public IEnumerator ShiftPaycheck_RewardsExtinguishAndRescue_DeductsDamage_And_F9TogglesControlsHint()
        {
            SceneContext ctx = Object.FindFirstObjectByType<SceneContext>();
            IBlameTrackerService blameService = ctx.Container.Resolve<IBlameTrackerService>();
            SignalBus signalBus = ctx.Container.Resolve<SignalBus>();
            GameHudPresenter hud = Object.FindFirstObjectByType<GameHudPresenter>();
            Assert.IsNotNull(hud);

            // 1. Extinguish fire (+$150) and rescue cat (+$300) -> +$450 HERO BONUS
            signalBus.Fire(new FireExtinguishedOneSignal(Vector3.zero));
            signalBus.Fire(new RescueTargetSavedSignal(RescueTargetKind.Cat, Vector3.zero));
            yield return null;

            Assert.AreEqual(450, blameService.TotalEarnedDollars);
            Assert.AreEqual(450, blameService.ShiftPaycheckDollars);

            // 2. Record damage (-$600) -> -$150 IN DEBT
            blameService.RecordIncident(BlameCategory.Property, "Smashed Vase", 600, Vector3.zero);
            yield return null;

            Assert.AreEqual(600, blameService.TotalDamageDollars);
            Assert.AreEqual(-150, blameService.ShiftPaycheckDollars);

            // 3. F9 toggles controls hint visibility for clean capture
            Transform controlsTransform = hud.transform.Find("ControlsHintText");
            Assert.IsNotNull(controlsTransform);
            Assert.IsTrue(controlsTransform.gameObject.activeSelf);

            _keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.F9));
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;

            Assert.IsFalse(controlsTransform.gameObject.activeSelf, "F9 must hide ControlsHintText for clean capture");
        }
    }
}
