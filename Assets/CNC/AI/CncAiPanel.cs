using UnityEngine;
using UnityEngine.UI;

namespace CncTwin
{
    public static class CncMaintenanceGuidance
    {
        public static (string component, string action) For(CncFault fault) => fault switch
        {
            CncFault.SpindleOverheating => ("Spindle assembly", "Inspect cooling and lubrication."),
            CncFault.BearingDegradation => ("Spindle bearing housing", "Inspect bearings and alignment."),
            CncFault.ExcessiveToolWear => ("Cutting tool", "Inspect the edge and assess replacement."),
            CncFault.MotorOverload => ("Spindle motor", "Review cutting load and motor condition."),
            CncFault.LowCoolant => ("Coolant reservoir", "Inspect supply and circulation."),
            _ => ("None indicated", "Continue routine monitoring.")
        };
    }

    public sealed class CncAiPanel : MonoBehaviour
    {
        [SerializeField] private CncLiveInference source;
        [SerializeField] private Text diagnosis, warning, detail;
        public void Configure(CncLiveInference model, Text forecast, Text future, Text info)
        { source = model; diagnosis = forecast; warning = future; detail = info; }
        private void OnEnable() { source.Updated += Refresh; Refresh(); }
        private void OnDisable() { if (source) source.Updated -= Refresh; }
        private void Refresh()
        {
            bool available = source.Availability == "Available";
            diagnosis.text = available
                ? $"Diagnosis  {CncTelemetryPanel.FaultNames[(int)source.Prediction]}  ·  {source.Confidence:P1}"
                : $"Diagnosis  {source.Availability}  ({source.History}/11)";
            warning.text = source.EarlyWarning.HasValue
                ? $"30 s critical-condition estimate  {source.EarlyWarning.Value:P1}" + (source.WarningActive ? "  ·  WARNING" : "")
                : "30 s critical-condition estimate  —";
            warning.color = source.WarningActive ? new Color(1f, .77f, .41f) : new Color(.68f, .79f, .84f);
            var guide = CncMaintenanceGuidance.For(source.Prediction);
            detail.text = available
                ? $"Component  {guide.component}\nPredefined education  {guide.action}\n{source.Version}  ·  {source.Timestamp:HH:mm:ss} UTC  ·  {source.Milliseconds:F3} ms  ·  Available"
                : $"{source.Version}  ·  {source.Availability}";
        }
    }
}
