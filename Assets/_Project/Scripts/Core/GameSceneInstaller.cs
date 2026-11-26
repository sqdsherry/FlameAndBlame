using FlameAndBlame.Fire;
using FlameAndBlame.Juice;
using FlameAndBlame.Player;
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

        public override void InstallBindings()
        {
            SignalBusInstaller.Install(Container);

            Container.DeclareSignal<FireCountChangedSignal>().OptionalSubscriber();
            Container.DeclareSignal<DamageAddedSignal>().OptionalSubscriber();
            Container.DeclareSignal<WaterSprayTickSignal>().OptionalSubscriber();
            Container.DeclareSignal<PlayerSlamSignal>().OptionalSubscriber();
            Container.DeclareSignal<PropImpactSignal>().OptionalSubscriber();
            Container.DeclareSignal<TeammateKnockedBackSignal>().OptionalSubscriber();
            Container.DeclareSignal<GasExplosionSignal>().OptionalSubscriber();
            Container.DeclareSignal<FireExtinguishedOneSignal>().OptionalSubscriber();
            Container.DeclareSignal<AllFiresExtinguishedSignal>().OptionalSubscriber();
            Container.DeclareSignal<InteractionPromptSignal>().OptionalSubscriber();
            Container.DeclareSignal<PlayerLandedSignal>().OptionalSubscriber();
            Container.DeclareSignal<TrampolineBounceSignal>().OptionalSubscriber();
            Container.DeclareSignal<FloorBreachedSignal>().OptionalSubscriber();

            Container.BindInterfacesAndSelfTo<PlayerInputReader>().AsSingle();
            Container.BindInterfacesAndSelfTo<FireRegistry>().AsSingle();
            Container.BindInterfacesAndSelfTo<DamageService>().AsSingle();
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
        }

        public void SetSceneReferences(
            FirstPersonMotor motor,
            CameraJuiceController cameraJuice,
            GameHudPresenter hudPresenter)
        {
            firstPersonMotor = motor;
            cameraJuiceController = cameraJuice;
            gameHudPresenter = hudPresenter;
        }
    }
}
