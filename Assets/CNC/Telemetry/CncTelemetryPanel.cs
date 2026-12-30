using System;
using UnityEngine;
using UnityEngine.UI;

namespace CncTwin
{
    [DisallowMultipleComponent]
    public sealed class CncTelemetryPanel : MonoBehaviour
    {
        public static readonly string[] FaultNames =
        {
            "Normal operation", "Spindle overheating", "Bearing degradation",
            "Excessive tool wear", "Motor overload", "Low coolant"
        };

        [SerializeField] private CncTelemetry telemetry;
        [SerializeField] private Text[] readings;
        [SerializeField] private Text[] levels;
        [SerializeField] private Text overall;
        [SerializeField] private Text activeFault;
        [SerializeField] private Text severityStatus;
        [SerializeField] private Dropdown scenario;
        [SerializeField] private Slider severity;
        [SerializeField] private Button inject;
        [SerializeField] private Button clear;
        private bool bound;

        public void Configure(CncTelemetry source, Text[] values, Text[] alerts, Text overallAlert, Text faultLabel,
            Text severityLabel, Dropdown scenarioDropdown, Slider severitySlider, Button injectButton, Button clearButton)
        {
            telemetry = source;
            readings = values;
            levels = alerts;
            overall = overallAlert;
            activeFault = faultLabel;
            severityStatus = severityLabel;
            scenario = scenarioDropdown;
            severity = severitySlider;
            inject = injectButton;
            clear = clearButton;
        }

        private void OnEnable()
        {
            if (!(telemetry && overall && activeFault && severityStatus && scenario && severity && inject && clear) ||
                !HasTexts(readings, 7) || !HasTexts(levels, 6))
            {
                Debug.LogError("CNC telemetry dashboard has incomplete references.", this);
                enabled = false;
                return;
            }

            inject.onClick.AddListener(Inject);
            clear.onClick.AddListener(Clear);
            severity.onValueChanged.AddListener(telemetry.SetSeverity);
            telemetry.Machine.ResetPerformed += ResetControls;
            bound = true;
        }

        private static bool HasTexts(Text[] texts, int length) =>
            texts != null && texts.Length == length && Array.TrueForAll(texts, text => text != null);

        private void LateUpdate()
        {
            var value = telemetry.Reading;
            readings[0].text = $"{value.Temperature:F1} °C";
            readings[1].text = $"{value.Vibration:F2} mm/s";
            readings[2].text = $"{value.Rpm:N0} RPM";
            readings[3].text = $"{value.Current:F1} A";
            readings[4].text = $"{value.Wear:F1} %";
            readings[5].text = $"{value.Force:F0} N";
            readings[6].text = $"{value.Coolant:F1} %";
            RenderAlert(levels[0], value.TemperatureAlert);
            RenderAlert(levels[1], value.VibrationAlert);
            RenderAlert(levels[2], value.CurrentAlert);
            RenderAlert(levels[3], value.WearAlert);
            RenderAlert(levels[4], value.ForceAlert);
            RenderAlert(levels[5], value.CoolantAlert);
            RenderAlert(overall, value.OverallAlert);

            activeFault.text = FaultNames[(int)telemetry.Fault];
            severityStatus.text = telemetry.Fault == CncFault.Normal
                ? $"Set severity  {severity.value:P0}"
                : $"Applied  {telemetry.AppliedSeverity:P0}  /  Target  {telemetry.TargetSeverity:P0}";
        }

        private static void RenderAlert(Text text, CncAlert level)
        {
            text.text = level.ToString().ToUpperInvariant();
            text.color = level switch
            {
                CncAlert.Warning => new Color(1f, 0.77f, 0.41f),
                CncAlert.Critical => new Color(1f, 0.48f, 0.50f),
                _ => new Color(0.35f, 0.94f, 0.71f)
            };
        }

        private void Inject() => telemetry.Inject((CncFault)scenario.value, severity.value);

        private void Clear()
        {
            telemetry.ClearFault();
            ResetControls();
        }

        private void ResetControls()
        {
            scenario.SetValueWithoutNotify((int)CncFault.Normal);
            severity.SetValueWithoutNotify(0.75f);
        }

        private void OnDisable()
        {
            if (!bound)
                return;

            inject.onClick.RemoveListener(Inject);
            clear.onClick.RemoveListener(Clear);
            severity.onValueChanged.RemoveListener(telemetry.SetSeverity);
            telemetry.Machine.ResetPerformed -= ResetControls;
            bound = false;
        }
    }
}
