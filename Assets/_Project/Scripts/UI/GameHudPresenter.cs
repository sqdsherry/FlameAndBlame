using System;
using System.Collections.Generic;
using System.Text;
using FlameAndBlame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Zenject;

namespace FlameAndBlame.UI
{
    public class GameHudPresenter : MonoBehaviour
    {
        [Serializable]
        public class RescueBracketItem
        {
            public RectTransform root;
            public Text label;
            public Image[] corners;
            [NonSerialized] public string cachedName;
            [NonSerialized] public float cachedMass = -1f;
        }

        [SerializeField] private Text firesLeftText;
        [SerializeField] private Text rescuedText;
        [SerializeField] private Text damageText;
        [SerializeField] private Text promptText;
        [SerializeField] private Text controlsHintText;
        [SerializeField] private Text pressureLabelText;
        [SerializeField] private Image pressureFillImage;
        [SerializeField] private GameObject victoryBannerRoot;
        [SerializeField] private Text victorySummaryText;
        [SerializeField] private Text activeToolText;
        [SerializeField] private Text[] blameToastTexts = Array.Empty<Text>();
        [SerializeField] private RescueBracketItem[] rescueBrackets = Array.Empty<RescueBracketItem>();

        private SignalBus _signalBus;
        private IFireRegistry _fireRegistry;
        private IRescueRegistry _rescueRegistry;
        private IDamageService _damageService;
        private IBlameTrackerService _blameService;
        private RescueConfig _rescueConfig;
        private Canvas _canvas;

        private readonly float[] _toastTimers = new float[4];
        private readonly List<BlameIncident> _receiptBuffer = new List<BlameIncident>(32);
        private readonly StringBuilder _receiptSb = new StringBuilder(512);

        private float _damagePopTimer;
        private int _lastTotalDollars;
        private int _lastEarnedDollars;
        private int _lastPaycheckDollars;
        private int _lastRescuedCount;
        private int _lastRescueTotal;
        private float _lastPressure;
        private int _activeBracketCount;
        private bool _hasShownDebtToast;
        private bool _cleanCaptureHud;

        [Inject]
        public void Construct(
            SignalBus signalBus,
            IFireRegistry fireRegistry,
            IRescueRegistry rescueRegistry,
            IDamageService damageService,
            [InjectOptional] RescueConfig rescueConfig,
            [InjectOptional] IBlameTrackerService blameService = null)
        {
            _signalBus = signalBus;
            _fireRegistry = fireRegistry;
            _rescueRegistry = rescueRegistry;
            _damageService = damageService;
            _rescueConfig = rescueConfig;
            _blameService = blameService;
        }

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            EnsureDefaultFont();
            if (victoryBannerRoot != null)
            {
                victoryBannerRoot.SetActive(false);
            }
            if (promptText != null)
            {
                promptText.text = string.Empty;
            }
            HideAllRescueBrackets();
        }

        private void Start()
        {
            if (_signalBus != null)
            {
                _signalBus.Subscribe<FireCountChangedSignal>(HandleFireCountChanged);
                _signalBus.Subscribe<RescueCountChangedSignal>(HandleRescueCountChanged);
                _signalBus.Subscribe<DamageAddedSignal>(HandleDamageAdded);
                _signalBus.Subscribe<WaterSprayTickSignal>(HandleWaterSprayTick);
                _signalBus.Subscribe<InteractionPromptSignal>(HandleInteractionPrompt);
                _signalBus.Subscribe<AllObjectivesCompletedSignal>(HandleAllObjectivesCompleted);
                _signalBus.Subscribe<ToolEquippedSignal>(HandleToolEquipped);
                _signalBus.Subscribe<BlameIncidentRecordedSignal>(HandleBlameIncidentRecorded);
                _signalBus.Subscribe<PaycheckChangedSignal>(HandlePaycheckChanged);
            }

            if (_fireRegistry != null)
            {
                UpdateFiresText(_fireRegistry.ActiveFireCount, _fireRegistry.TotalFireCount);
            }

            if (_rescueRegistry != null)
            {
                _lastRescuedCount = _rescueRegistry.RescuedCount;
                _lastRescueTotal = _rescueRegistry.TotalCount;
                UpdateRescuedText(_lastRescuedCount, _lastRescueTotal);
            }

            if (_blameService != null)
            {
                _lastTotalDollars = _blameService.TotalDamageDollars;
                _lastEarnedDollars = _blameService.TotalEarnedDollars;
                _lastPaycheckDollars = _blameService.ShiftPaycheckDollars;
                UpdatePaycheckText(_lastPaycheckDollars);
            }
            else if (_damageService != null)
            {
                _lastTotalDollars = _damageService.TotalDamageDollars;
                _lastPaycheckDollars = -_lastTotalDollars;
                UpdatePaycheckText(_lastPaycheckDollars);
            }

            UpdatePressureUi(0f);

            if (controlsHintText != null)
            {
                controlsHintText.text = "[1] Hose  [2] Axe  |  [LMB] Spray / Chop  |  [Space] Jet-Jump  |  [E] Carry / Throw / Grab  |  [G] Drop Hose  |  [F9] Clean HUD  |  [R] Restart  |  [Esc] Cursor";
            }
        }

        private void OnDestroy()
        {
            if (_signalBus != null)
            {
                _signalBus.TryUnsubscribe<FireCountChangedSignal>(HandleFireCountChanged);
                _signalBus.TryUnsubscribe<RescueCountChangedSignal>(HandleRescueCountChanged);
                _signalBus.TryUnsubscribe<DamageAddedSignal>(HandleDamageAdded);
                _signalBus.TryUnsubscribe<WaterSprayTickSignal>(HandleWaterSprayTick);
                _signalBus.TryUnsubscribe<InteractionPromptSignal>(HandleInteractionPrompt);
                _signalBus.TryUnsubscribe<AllObjectivesCompletedSignal>(HandleAllObjectivesCompleted);
                _signalBus.TryUnsubscribe<ToolEquippedSignal>(HandleToolEquipped);
                _signalBus.TryUnsubscribe<BlameIncidentRecordedSignal>(HandleBlameIncidentRecorded);
                _signalBus.TryUnsubscribe<PaycheckChangedSignal>(HandlePaycheckChanged);
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
            {
                _cleanCaptureHud = !_cleanCaptureHud;
                if (controlsHintText != null)
                {
                    controlsHintText.gameObject.SetActive(!_cleanCaptureHud);
                }
            }

            if (_damagePopTimer > 0f && damageText != null)
            {
                _damagePopTimer = Mathf.Max(0f, _damagePopTimer - Time.deltaTime * 4f);
                float scale = 1f + _damagePopTimer * 0.28f;
                damageText.rectTransform.localScale = Vector3.one * scale;
            }

            if (_lastPaycheckDollars < 0 && damageText != null)
            {
                float pulse = Mathf.PingPong(Time.time * 5f, 1f);
                damageText.color = Color.Lerp(new Color(1f, 0.22f, 0.2f), new Color(1f, 0.65f, 0.55f), pulse);
            }

            if (pressureLabelText != null && _lastPressure >= 0.8f)
            {
                bool flash = Mathf.PingPong(Time.time * 10f, 1f) > 0.5f;
                pressureLabelText.text = "OVERPRESSURE!";
                pressureLabelText.color = flash ? new Color(1f, 0.25f, 0.2f) : Color.white;
            }

            if (blameToastTexts != null)
            {
                int count = Mathf.Min(blameToastTexts.Length, _toastTimers.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_toastTimers[i] > 0f)
                    {
                        _toastTimers[i] -= Time.deltaTime;
                        if (_toastTimers[i] <= 0f && blameToastTexts[i] != null)
                        {
                            blameToastTexts[i].text = string.Empty;
                        }
                    }
                }
            }
        }

        public void BeginRescueBracketFrame()
        {
            _activeBracketCount = 0;
        }

        public void PushRescueBracket(Vector2 minScreen, Vector2 maxScreen, string displayName, float massKg, float weight01)
        {
            if (rescueBrackets == null || _activeBracketCount >= rescueBrackets.Length)
            {
                return;
            }

            RescueBracketItem item = rescueBrackets[_activeBracketCount++];
            if (item == null || item.root == null)
            {
                return;
            }

            if (!item.root.gameObject.activeSelf)
            {
                item.root.gameObject.SetActive(true);
            }

            float scaleFactor = _canvas != null && _canvas.scaleFactor > 0.001f ? _canvas.scaleFactor : 1f;
            Vector2 canvasMin = minScreen / scaleFactor;
            Vector2 canvasMax = maxScreen / scaleFactor;
            Vector2 center = (canvasMin + canvasMax) * 0.5f;
            Vector2 rawSize = canvasMax - canvasMin + new Vector2(18f, 18f);
            Vector2 size = new Vector2(Mathf.Max(56f, rawSize.x), Mathf.Max(56f, rawSize.y));

            item.root.anchoredPosition = center;
            item.root.sizeDelta = size;

            Color baseColor = _rescueConfig != null ? _rescueConfig.bracketColor : new Color(1f, 0.86f, 0.24f, 1f);
            baseColor.a = Mathf.Clamp01(weight01);

            if (item.corners != null)
            {
                for (int i = 0; i < item.corners.Length; i++)
                {
                    if (item.corners[i] != null)
                    {
                        item.corners[i].color = baseColor;
                    }
                }
            }

            if (item.label != null)
            {
                if (!string.Equals(item.cachedName, displayName, StringComparison.Ordinal) ||
                    Mathf.Abs(item.cachedMass - massKg) > 0.05f)
                {
                    item.cachedName = displayName;
                    item.cachedMass = massKg;
                    item.label.text = $"{displayName} ({massKg:0.#}kg)";
                }

                Color labelColor = baseColor;
                labelColor.a = Mathf.Clamp01(weight01 * 1.1f);
                item.label.color = labelColor;
            }
        }

        public void EndRescueBracketFrame()
        {
            if (rescueBrackets == null)
            {
                return;
            }

            for (int i = _activeBracketCount; i < rescueBrackets.Length; i++)
            {
                RescueBracketItem item = rescueBrackets[i];
                if (item != null && item.root != null && item.root.gameObject.activeSelf)
                {
                    item.root.gameObject.SetActive(false);
                }
            }
        }

        public void SetReferences(
            Text firesText,
            Text rescuedCounterText,
            Text dmgText,
            Text interactPrompt,
            Text controlsText,
            Text pressureText,
            Image pressureFill,
            GameObject victoryRoot,
            Text victoryText,
            RescueBracketItem[] brackets)
        {
            firesLeftText = firesText;
            rescuedText = rescuedCounterText;
            damageText = dmgText;
            promptText = interactPrompt;
            controlsHintText = controlsText;
            pressureLabelText = pressureText;
            pressureFillImage = pressureFill;
            victoryBannerRoot = victoryRoot;
            victorySummaryText = victoryText;
            rescueBrackets = brackets ?? Array.Empty<RescueBracketItem>();
        }

        public void SetBlameHudReferences(Text toolText, Text[] toasts)
        {
            activeToolText = toolText;
            blameToastTexts = toasts ?? Array.Empty<Text>();
        }

        private void HandleToolEquipped(ToolEquippedSignal signal)
        {
            if (activeToolText != null)
            {
                activeToolText.text = $"TOOL [{signal.ToolSlot + 1}]: {signal.ToolName.ToUpperInvariant()}";
            }
        }

        private void HandleBlameIncidentRecorded(BlameIncidentRecordedSignal signal)
        {
            if (blameToastTexts == null || blameToastTexts.Length == 0)
            {
                return;
            }

            // Shift existing toasts down
            for (int i = Mathf.Min(blameToastTexts.Length, _toastTimers.Length) - 1; i > 0; i--)
            {
                if (blameToastTexts[i] != null && blameToastTexts[i - 1] != null)
                {
                    blameToastTexts[i].text = blameToastTexts[i - 1].text;
                    blameToastTexts[i].color = blameToastTexts[i - 1].color;
                }
                _toastTimers[i] = _toastTimers[i - 1];
            }

            if (blameToastTexts[0] != null)
            {
                if (signal.Category == BlameCategory.StyleBonus)
                {
                    blameToastTexts[0].text = $"STYLE! {signal.Description}";
                    blameToastTexts[0].color = new Color(0.35f, 0.95f, 1f, 1f);
                }
                else
                {
                    blameToastTexts[0].text = $"+${signal.DeltaDollars:N0} {signal.Description}";
                    blameToastTexts[0].color = new Color(1f, 0.48f, 0.32f, 1f);
                }
                _toastTimers[0] = 3.0f;
            }
        }

        private void HandleFireCountChanged(FireCountChangedSignal signal)
        {
            UpdateFiresText(signal.Remaining, signal.Total);
        }

        private void HandleRescueCountChanged(RescueCountChangedSignal signal)
        {
            _lastRescuedCount = signal.Rescued;
            _lastRescueTotal = signal.Total;
            UpdateRescuedText(signal.Rescued, signal.Total);
        }

        private void HandleDamageAdded(DamageAddedSignal signal)
        {
            _lastTotalDollars = signal.TotalDollars;
            if (_blameService == null)
            {
                _lastPaycheckDollars = -_lastTotalDollars;
                UpdatePaycheckText(_lastPaycheckDollars);
            }
            _damagePopTimer = 1f;

            if (victoryBannerRoot != null && victoryBannerRoot.activeSelf)
            {
                RefreshVictorySummary();
            }
        }

        private void HandlePaycheckChanged(PaycheckChangedSignal signal)
        {
            _lastPaycheckDollars = signal.PaycheckDollars;
            _lastEarnedDollars = signal.EarnedDollars;
            _lastTotalDollars = signal.DamageDollars;
            UpdatePaycheckText(_lastPaycheckDollars);
            _damagePopTimer = 1f;

            if (!_hasShownDebtToast && _lastPaycheckDollars < 0)
            {
                _hasShownDebtToast = true;
                PushToast("BUDGET EXCEEDED! YOU ARE PAYING FOR THIS!", new Color(1f, 0.25f, 0.2f, 1f), 4.5f);
            }

            if (victoryBannerRoot != null && victoryBannerRoot.activeSelf)
            {
                RefreshVictorySummary();
            }
        }

        private void PushToast(string message, Color color, float duration)
        {
            if (blameToastTexts == null || blameToastTexts.Length == 0)
            {
                return;
            }

            for (int i = Mathf.Min(blameToastTexts.Length, _toastTimers.Length) - 1; i > 0; i--)
            {
                if (blameToastTexts[i] != null && blameToastTexts[i - 1] != null)
                {
                    blameToastTexts[i].text = blameToastTexts[i - 1].text;
                    blameToastTexts[i].color = blameToastTexts[i - 1].color;
                }
                _toastTimers[i] = _toastTimers[i - 1];
            }

            if (blameToastTexts[0] != null)
            {
                blameToastTexts[0].text = message;
                blameToastTexts[0].color = color;
                _toastTimers[0] = duration;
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

        private void HandleAllObjectivesCompleted()
        {
            if (victoryBannerRoot != null)
            {
                victoryBannerRoot.SetActive(true);
            }

            RefreshVictorySummary();
        }

        private void RefreshVictorySummary()
        {
            if (victorySummaryText == null)
            {
                return;
            }

            _receiptSb.Clear();
            _receiptSb.AppendLine($"SHIFT COMPLETE! ({_lastRescuedCount}/{_lastRescueTotal} Rescued)");
            _receiptSb.AppendLine("=== OFFICIAL BLAME RECEIPT ===");

            if (_blameService != null)
            {
                _blameService.BuildAggregatedReceipt(_receiptBuffer);
                int maxLines = Mathf.Min(_receiptBuffer.Count, 8);
                for (int i = 0; i < maxLines; i++)
                {
                    BlameIncident inc = _receiptBuffer[i];
                    string countStr = inc.Count > 1 ? $" x{inc.Count}" : string.Empty;
                    string costStr = inc.CostDollars > 0 ? $"${inc.CostDollars:N0}" : "STYLE!";
                    _receiptSb.AppendLine($"- {inc.Description}{countStr}: {costStr}");
                }
            }

            _receiptSb.AppendLine($"EARNED (Rescues/Fires): +${_lastEarnedDollars:N0}");
            _receiptSb.AppendLine($"DAMAGE DEDUCTIONS: -${_lastTotalDollars:N0}");
            string paycheckLine = _lastPaycheckDollars < 0
                ? $"FINAL PAYCHECK: -${Mathf.Abs(_lastPaycheckDollars):N0} (YOU OWE THE CITY!)"
                : $"FINAL PAYCHECK: +${_lastPaycheckDollars:N0} (IN BUDGET!)";
            _receiptSb.AppendLine(paycheckLine);
            _receiptSb.Append("Press [R] to Cause More Chaos");

            victorySummaryText.text = _receiptSb.ToString();
        }

        private void UpdateFiresText(int remaining, int total)
        {
            if (firesLeftText != null)
            {
                firesLeftText.text = $"Fires Left: {remaining} / {total}";
            }
        }

        private void UpdateRescuedText(int rescued, int total)
        {
            if (rescuedText != null)
            {
                rescuedText.text = $"Rescued: {rescued} / {total}";
            }
        }

        private void UpdatePaycheckText(int paycheckDollars)
        {
            if (damageText == null)
            {
                return;
            }

            if (paycheckDollars >= 200)
            {
                damageText.text = $"PAYCHECK: +${paycheckDollars:N0} [HERO BONUS]";
                damageText.color = new Color(0.45f, 1f, 0.52f);
            }
            else if (paycheckDollars >= 0)
            {
                damageText.text = $"PAYCHECK: +${paycheckDollars:N0} [CAREFUL...]";
                damageText.color = new Color(1f, 0.86f, 0.28f);
            }
            else
            {
                damageText.text = $"PAYCHECK: -${Mathf.Abs(paycheckDollars):N0} [IN DEBT — FIRED!]";
                damageText.color = new Color(1f, 0.22f, 0.2f);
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

        private void HideAllRescueBrackets()
        {
            if (rescueBrackets == null)
            {
                return;
            }

            for (int i = 0; i < rescueBrackets.Length; i++)
            {
                if (rescueBrackets[i] != null && rescueBrackets[i].root != null)
                {
                    rescueBrackets[i].root.gameObject.SetActive(false);
                }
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
            AssignFontIfMissing(rescuedText, font);
            AssignFontIfMissing(damageText, font);
            AssignFontIfMissing(promptText, font);
            AssignFontIfMissing(controlsHintText, font);
            AssignFontIfMissing(pressureLabelText, font);
            AssignFontIfMissing(victorySummaryText, font);

            if (rescueBrackets != null)
            {
                for (int i = 0; i < rescueBrackets.Length; i++)
                {
                    if (rescueBrackets[i] != null)
                    {
                        AssignFontIfMissing(rescueBrackets[i].label, font);
                    }
                }
            }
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
