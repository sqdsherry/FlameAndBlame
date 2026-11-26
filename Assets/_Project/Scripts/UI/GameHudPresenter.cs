using FlameAndBlame.Core;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace FlameAndBlame.UI
{
    public class GameHudPresenter : MonoBehaviour
    {
        [SerializeField] private Text firesLeftText;
        [SerializeField] private Text damageText;
        [SerializeField] private Text promptText;
        [SerializeField] private Text controlsHintText;
        [SerializeField] private Text pressureLabelText;
        [SerializeField] private Image pressureFillImage;
        [SerializeField] private GameObject victoryBannerRoot;
        [SerializeField] private Text victorySummaryText;

        private SignalBus _signalBus;
        private IFireRegistry _fireRegistry;
        private IDamageService _damageService;

        private float _damagePopTimer;
        private int _lastTotalDollars;
        private float _lastPressure;

        [Inject]
        public void Construct(SignalBus signalBus, IFireRegistry fireRegistry, IDamageService damageService)
        {
            _signalBus = signalBus;
            _fireRegistry = fireRegistry;
            _damageService = damageService;
        }

        private void Awake()
        {
            EnsureDefaultFont();
            if (victoryBannerRoot != null)
            {
                victoryBannerRoot.SetActive(false);
            }
            if (promptText != null)
            {
                promptText.text = string.Empty;
            }
        }

        private void Start()
        {
            if (_signalBus != null)
            {
                _signalBus.Subscribe<FireCountChangedSignal>(HandleFireCountChanged);
                _signalBus.Subscribe<DamageAddedSignal>(HandleDamageAdded);
                _signalBus.Subscribe<WaterSprayTickSignal>(HandleWaterSprayTick);
                _signalBus.Subscribe<InteractionPromptSignal>(HandleInteractionPrompt);
                _signalBus.Subscribe<AllFiresExtinguishedSignal>(HandleAllFiresExtinguished);
            }

            if (_fireRegistry != null)
            {
                UpdateFiresText(_fireRegistry.ActiveFireCount, _fireRegistry.TotalFireCount);
            }

            if (_damageService != null)
            {
                _lastTotalDollars = _damageService.TotalDamageDollars;
                UpdateDamageText(_lastTotalDollars);
            }

            UpdatePressureUi(0f);

            if (controlsHintText != null)
            {
                controlsHintText.text = "[LMB] Spray (Recoil!)  |  [Space] Jet-Jump  |  [G] Drop Rogue Hose  |  [E] Grab  |  [R] Restart  |  [Esc] Cursor";
            }
        }

        private void OnDestroy()
        {
            if (_signalBus != null)
            {
                _signalBus.TryUnsubscribe<FireCountChangedSignal>(HandleFireCountChanged);
                _signalBus.TryUnsubscribe<DamageAddedSignal>(HandleDamageAdded);
                _signalBus.TryUnsubscribe<WaterSprayTickSignal>(HandleWaterSprayTick);
                _signalBus.TryUnsubscribe<InteractionPromptSignal>(HandleInteractionPrompt);
                _signalBus.TryUnsubscribe<AllFiresExtinguishedSignal>(HandleAllFiresExtinguished);
            }
        }

        private void Update()
        {
            if (_damagePopTimer > 0f && damageText != null)
            {
                _damagePopTimer = Mathf.Max(0f, _damagePopTimer - Time.deltaTime * 4f);
                float scale = 1f + _damagePopTimer * 0.28f;
                damageText.rectTransform.localScale = Vector3.one * scale;
            }

            if (pressureLabelText != null && _lastPressure >= 0.8f)
            {
                bool flash = Mathf.PingPong(Time.time * 10f, 1f) > 0.5f;
                pressureLabelText.text = "OVERPRESSURE!";
                pressureLabelText.color = flash ? new Color(1f, 0.25f, 0.2f) : Color.white;
            }
        }

        public void SetReferences(
            Text firesText,
            Text dmgText,
            Text interactPrompt,
            Text controlsText,
            Text pressureText,
            Image pressureFill,
            GameObject victoryRoot,
            Text victoryText)
        {
            firesLeftText = firesText;
            damageText = dmgText;
            promptText = interactPrompt;
            controlsHintText = controlsText;
            pressureLabelText = pressureText;
            pressureFillImage = pressureFill;
            victoryBannerRoot = victoryRoot;
            victorySummaryText = victoryText;
        }

        private void HandleFireCountChanged(FireCountChangedSignal signal)
        {
            UpdateFiresText(signal.Remaining, signal.Total);
        }

        private void HandleDamageAdded(DamageAddedSignal signal)
        {
            _lastTotalDollars = signal.TotalDollars;
            UpdateDamageText(signal.TotalDollars);
            _damagePopTimer = 1f;

            if (victoryBannerRoot != null && victoryBannerRoot.activeSelf && victorySummaryText != null)
            {
                victorySummaryText.text = $"ALL FIRES EXTINGUISHED!\nCollateral Damage: ${_lastTotalDollars:N0}\nPress [R] to Cause More Chaos";
            }
        }

        private void HandleWaterSprayTick(WaterSprayTickSignal signal)
        {
            UpdatePressureUi(signal.Pressure01);
        }

        private void HandleInteractionPrompt(InteractionPromptSignal signal)
        {
            if (promptText != null)
            {
                promptText.text = signal.PromptText ?? string.Empty;
            }
        }

        private void HandleAllFiresExtinguished()
        {
            if (victoryBannerRoot != null)
            {
                victoryBannerRoot.SetActive(true);
            }

            if (victorySummaryText != null)
            {
                victorySummaryText.text = $"ALL FIRES EXTINGUISHED!\nCollateral Damage: ${_lastTotalDollars:N0}\nPress [R] to Cause More Chaos";
            }
        }

        private void UpdateFiresText(int remaining, int total)
        {
            if (firesLeftText != null)
            {
                firesLeftText.text = $"Fires Left: {remaining} / {total}";
            }
        }

        private void UpdateDamageText(int dollars)
        {
            if (damageText != null)
            {
                damageText.text = $"Damage: ${dollars:N0}";
            }
        }

        private void UpdatePressureUi(float pressure01)
        {
            _lastPressure = Mathf.Clamp01(pressure01);
            if (pressureFillImage != null)
            {
                pressureFillImage.fillAmount = _lastPressure;
                pressureFillImage.color = Color.Lerp(new Color(0.2f, 0.78f, 1f), new Color(1f, 0.25f, 0.18f), _lastPressure);
            }

            if (pressureLabelText != null && _lastPressure < 0.8f)
            {
                pressureLabelText.text = $"PRESSURE {Mathf.RoundToInt(_lastPressure * 100f)}%";
                pressureLabelText.color = Color.white;
            }
        }

        private void EnsureDefaultFont()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            if (font == null)
            {
                return;
            }

            AssignFontIfMissing(firesLeftText, font);
            AssignFontIfMissing(damageText, font);
            AssignFontIfMissing(promptText, font);
            AssignFontIfMissing(controlsHintText, font);
            AssignFontIfMissing(pressureLabelText, font);
            AssignFontIfMissing(victorySummaryText, font);
        }

        private static void AssignFontIfMissing(Text label, Font font)
        {
            if (label != null && label.font == null)
            {
                label.font = font;
            }
        }
    }
}
