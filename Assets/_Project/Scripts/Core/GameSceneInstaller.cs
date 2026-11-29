using FlameAndBlame.Fire;
using FlameAndBlame.Juice;
using FlameAndBlame.Player;
using FlameAndBlame.Rescue;
using FlameAndBlame.UI;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Core
{
    public class GameSceneInstaller : MonoInstaller
    {
        [SerializeField] private FirstPersonMotor firstPersonMotor;
        [SerializeField] private CameraJuiceController cameraJuiceController;
        [SerializeField] private GameHudPresenter gameHudPresenter;
        [SerializeField] private RescueHighlightTracker rescueHighlightTracker;

        public override void InstallBindings()
        {
            SignalBusInstaller.Install(Container);

            Container.DeclareSignal<FireCountChangedSignal>().OptionalSubscriber();
            Container.DeclareSignal<DamageAddedSignal>().OptionalSubscriber();
            Container.DeclareSignal<WaterSprayTickSignal>().OptionalSubscriber();
            Container.DeclareSignal<PlayerSlamSignal>().OptionalSubscriber();
            Container.DeclareSignal<PropImpactSignal>().OptionalSubscriber();
            Container.DeclareSignal<GasExplosionSignal>().OptionalSubscriber();
            Container.DeclareSignal<FireExtinguishedOneSignal>().OptionalSubscriber();
            Container.DeclareSignal<AllFiresExtinguishedSignal>().OptionalSubscriber();
            Container.DeclareSignal<InteractionPromptSignal>().OptionalSubscriber();
            Container.DeclareSignal<PlayerLandedSignal>().OptionalSubscriber();
            Container.DeclareSignal<TrampolineBounceSignal>().OptionalSubscriber();
            Container.DeclareSignal<FloorBreachedSignal>().OptionalSubscriber();
            Container.DeclareSignal<RescueCountChangedSignal>().OptionalSubscriber();
            Container.DeclareSignal<RescueTargetSavedSignal>().OptionalSubscriber();
            Container.DeclareSignal<RescueHitSignal>().OptionalSubscriber();
            Container.DeclareSignal<AllObjectivesCompletedSignal>().OptionalSubscriber();
            Container.DeclareSignal<BlameIncidentRecordedSignal>().OptionalSubscriber();
            Container.DeclareSignal<ToolEquippedSignal>().OptionalSubscriber();
            Container.DeclareSignal<AxeSwungSignal>().OptionalSubscriber();
            Container.DeclareSignal<StructureCharredSignal>().OptionalSubscriber();
            Container.DeclareSignal<StructureCollapsedSignal>().OptionalSubscriber();
            Container.DeclareSignal<FireIgnitedSignal>().OptionalSubscriber();
            Container.DeclareSignal<PaycheckChangedSignal>().OptionalSubscriber();

            Container.BindInterfacesAndSelfTo<PlayerInputReader>().AsSingle();
            Container.BindInterfacesAndSelfTo<FireRegistry>().AsSingle();
            Container.BindInterfacesAndSelfTo<RescueRegistry>().AsSingle();
            Container.BindInterfacesAndSelfTo<BlameService>().AsSingle();
            Container.BindInterfacesAndSelfTo<GameLoopService>().AsSingle();
            Container.BindInterfacesAndSelfTo<ProceduralSoundBank>().AsSingle();
            Container.BindInterfacesAndSelfTo<JuiceFeedbackService>().AsSingle();

            if (firstPersonMotor != null)
            {
                Container.Bind<FirstPersonMotor>().FromInstance(firstPersonMotor).AsSingle();
            }

            if (cameraJuiceController != null)
            {
                Container.BindInterfacesAndSelfTo<CameraJuiceController>().FromInstance(cameraJuiceController).AsSingle();
            }

            if (gameHudPresenter != null)
            {
                Container.BindInterfacesAndSelfTo<GameHudPresenter>().FromInstance(gameHudPresenter).AsSingle();
            }

            if (rescueHighlightTracker != null)
            {
                Container.BindInterfacesAndSelfTo<RescueHighlightTracker>().FromInstance(rescueHighlightTracker).AsSingle();
            }
        }

        public void SetSceneReferences(
            FirstPersonMotor motor,
            CameraJuiceController cameraJuice,
            GameHudPresenter hudPresenter,
            RescueHighlightTracker highlightTracker = null)
        {
            firstPersonMotor = motor;
            cameraJuiceController = cameraJuice;
            gameHudPresenter = hudPresenter;
            rescueHighlightTracker = highlightTracker;
        }
    }
}
