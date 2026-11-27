using UnityEngine;

namespace FlameAndBlame.Juice
{
    public class FireTruckBeaconFlasher : MonoBehaviour
    {
        [SerializeField] private Light redLight;
        [SerializeField] private Light blueLight;
        [SerializeField] private Renderer redBeaconRenderer;
        [SerializeField] private Renderer blueBeaconRenderer;
        [SerializeField] private float flashHz = 3.2f;
        [SerializeField] private float maxLightIntensity = 6.5f;
        [SerializeField] private float maxEmission = 4.0f;

        private MaterialPropertyBlock _propBlock;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color RedGlow = new Color(1.0f, 0.14f, 0.12f, 1f);
        private static readonly Color BlueGlow = new Color(0.16f, 0.45f, 1.0f, 1f);

        private void Awake()
        {
            _propBlock = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float phase = Mathf.Sin(Time.time * flashHz * Mathf.PI * 2f);
            float redWeight = Mathf.Clamp01(phase * 1.4f);
            float blueWeight = Mathf.Clamp01(-phase * 1.4f);

            if (redLight != null)
            {
                redLight.intensity = maxLightIntensity * redWeight;
            }

            if (blueLight != null)
            {
                blueLight.intensity = maxLightIntensity * blueWeight;
            }

            ApplyBeaconEmission(redBeaconRenderer, RedGlow * (maxEmission * redWeight));
            ApplyBeaconEmission(blueBeaconRenderer, BlueGlow * (maxEmission * blueWeight));
        }

        public void SetReferences(Light redL, Light blueL, Renderer redRend, Renderer blueRend)
        {
            redLight = redL;
            blueLight = blueL;
            redBeaconRenderer = redRend;
            blueBeaconRenderer = blueRend;
        }

        private void ApplyBeaconEmission(Renderer rend, Color emission)
        {
            if (rend == null)
            {
                return;
            }

            rend.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(EmissionColorId, emission);
            rend.SetPropertyBlock(_propBlock);
        }
    }
}
