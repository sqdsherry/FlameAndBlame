using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

namespace FlameAndBlame.Core
{
    [CreateAssetMenu(fileName = "GameConfigsInstaller", menuName = "FlameAndBlame/Installers/Game Configs Installer")]
    public class GameConfigsInstaller : ScriptableObjectInstaller<GameConfigsInstaller>
    {
        public PlayerMovementConfig playerMovementConfig;
        public HydrantConfig hydrantConfig;
        public FireConfig fireConfig;
        public TeammateConfig teammateConfig;
        public JuiceConfig juiceConfig;
        public RescueConfig rescueConfig;
        public InputActionAsset inputActions;

        public override void InstallBindings()
        {
            if (playerMovementConfig == null) Debug.LogError("[GameConfigsInstaller] playerMovementConfig is null!");
            if (hydrantConfig == null) Debug.LogError("[GameConfigsInstaller] hydrantConfig is null!");
            if (fireConfig == null) Debug.LogError("[GameConfigsInstaller] fireConfig is null!");
            if (teammateConfig == null) Debug.LogError("[GameConfigsInstaller] teammateConfig is null!");
            if (juiceConfig == null) Debug.LogError("[GameConfigsInstaller] juiceConfig is null!");
            if (rescueConfig == null) Debug.LogError("[GameConfigsInstaller] rescueConfig is null!");
            if (inputActions == null) Debug.LogError("[GameConfigsInstaller] inputActions is null!");

            Container.BindInstance(playerMovementConfig).IfNotBound();
            Container.BindInstance(hydrantConfig).IfNotBound();
            Container.BindInstance(fireConfig).IfNotBound();
            Container.BindInstance(teammateConfig).IfNotBound();
            Container.BindInstance(juiceConfig).IfNotBound();
            Container.BindInstance(rescueConfig).IfNotBound();
            if (inputActions != null)
            {
                Container.BindInstance(inputActions).IfNotBound();
            }
        }
    }
}
