using FlameAndBlame.Core;
using UnityEngine;
using Zenject;

namespace FlameAndBlame.Juice
{
    [RequireComponent(typeof(Camera))]
    public class CameraJuiceController : MonoBehaviour
    {
        private Camera _camera;
        private JuiceConfig _config;
        private float _trauma;
        private float _targetFovBoost;
        private float _landingDipOffset;
        private Vector3 _baseLocalPosition;

        [Inject]
        public void Construct(JuiceConfig config)
        {
            _config = config;
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _baseLocalPosition = transform.localPosition;
        }

        public void AddTrauma(float amount)
        {
            _trauma = Mathf.Clamp01(_trauma + Mathf.Max(0f, amount));
        }

        public void SetRecoilBoost(float normalizedBoost)
        {
            _targetFovBoost = Mathf.Clamp01(normalizedBoost);
        }

        public void AddLandingDip(float amount)
        {
            _landingDipOffset = Mathf.Clamp(_landingDipOffset - Mathf.Abs(amount), -0.45f, 0f);
        }

        private void LateUpdate()
        {
            if (_config == null || _camera == null)
            {
                return;
            }

            _trauma = Mathf.Max(0f, _trauma - Time.deltaTime * 1.8f);
            float shake = _trauma * _trauma;

            float t = Time.time * 32f;
            Vector3 offset = new Vector3(
                (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * 2f,
                (Mathf.PerlinNoise(2.7f, t) - 0.5f) * 2f,
                0f
            ) * (shake * 0.35f);

            float roll = (Mathf.PerlinNoise(t, t * 0.7f) - 0.5f) * 2f * (shake * 5.5f);

            _landingDipOffset = Mathf.Lerp(_landingDipOffset, 0f, Time.deltaTime * 10f);
            transform.localPosition = _baseLocalPosition + offset + Vector3.up * _landingDipOffset;
            transform.localRotation = Quaternion.Euler(0f, 0f, roll);

            float targetFov = _config.baseFov + _config.maxRecoilFovBoost * _targetFovBoost;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, Time.deltaTime * 10f);
            _targetFovBoost = Mathf.MoveTowards(_targetFovBoost, 0f, Time.deltaTime * 3.5f);
        }
    }
}
