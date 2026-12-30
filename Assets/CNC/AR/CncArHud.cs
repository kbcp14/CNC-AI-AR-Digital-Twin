using UnityEngine;

namespace CncTwin.AR
{
    public sealed class CncArHud : MonoBehaviour
    {
        [SerializeField] private CncArPlacement placement;
        private GUIStyle panel, title, body, button, small;
        private Rect top, bottom;
        private int page, choice, guide;
        private float severity = .75f;
        private bool expanded = true;
        private static readonly string[] Tabs = { "Controls", "Sensors", "AI", "Guidance" };
        private static readonly string[] Steps = { "Place the CNC on a surface.", "Start machining and open Sensors.",
            "Choose and inject a simulated fault.", "Open AI and wait for trained inference.",
            "Inspect the highlighted part and open Guidance.", "Clear the fault or press Reset." };

        public void Configure(CncArPlacement controller) => placement = controller;

        private float Layout()
        {
            var safe = Screen.safeArea;
            if (safe.width <= 0) safe = new Rect(0, 0, Screen.width, Screen.height);
            float factor = Mathf.Min(safe.width / 440f, safe.height / 700f);
            float w = safe.width / factor - 20;
            float height = expanded && placement.Machine ? (page == 0 ? 380 : page == 1 ? 290 : 235) :
                !placement.Machine ? 150 : 108;
            top = new Rect(safe.x / factor + 10, (Screen.height - safe.yMax) / factor + 10, w, 85);
            bottom = new Rect(top.x, (Screen.height - safe.y) / factor - height - 10, w, height);
            return factor;
        }

        public bool Blocks(Vector2 pixel)
        {
            float scale = Layout();
            var point = new Vector2(pixel.x, Screen.height - pixel.y) / scale;
            return top.Contains(point) || bottom.Contains(point);
        }

        private void CreateStyles()
        {
            panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 8, 8) };
            title = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
            body = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            small = new GUIStyle(body) { fontSize = 13 };
            button = new GUIStyle(GUI.skin.button) { fontSize = 15, fixedHeight = 38 };
        }

        private void OnGUI()
        {
            if (!placement) return;
            if (panel == null) CreateStyles();
            float factor = Layout();
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(factor, factor, 1));
            GUI.enabled = Input.touchCount < 2 && !placement.Gesturing;
            GUILayout.BeginArea(top, panel);
            GUILayout.Label("CNC-01  /  AI AR Digital Twin", title);
            GUILayout.Label(placement.CameraStatus, body);
            GUILayout.Label(placement.Placing ? "Aim at a flat surface and tap to place." : "Pinch to scale  •  twist to rotate", small);
            GUILayout.EndArea();

            GUILayout.BeginArea(bottom, panel);
            var machine = placement.Machine;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(placement.Preview ? "Try camera AR" : "Simulation preview", button))
            { if (placement.Preview) placement.BeginAr(); else placement.EnterPreview(); }
            if (placement.CameraStalled)
            {
                if (GUILayout.Button("Retry camera", button)) placement.BeginAr();
            }
            else if (GUILayout.Button("Reset placement", button)) placement.RemoveMachine();
            if (machine && GUILayout.Button(expanded ? "Hide panel" : "Show panel", button)) expanded = !expanded;
            GUILayout.EndHorizontal();
            if (!machine)
            {
                GUILayout.Label(placement.CameraStalled
                    ? "No camera background received. Retry camera, or use Simulation preview. Check camera permission and Google Play Services for AR."
                    : placement.StartupMessage ?? (placement.Preview
                    ? "Tap the preview floor to place the CNC. Use Try camera AR to switch to your camera."
                    : "Move slowly over a well-lit horizontal surface. The ring marks a placement candidate."), body);
            }
            else if (expanded)
            {
                page = GUILayout.Toolbar(page, Tabs, button);
                var sensors = machine.GetComponent<CncTelemetry>();
                var ai = machine.GetComponent<CncLiveInference>();
                switch (page)
                {
                    case 0: Controls(machine, sensors); break;
                    case 1: Sensors(sensors.Reading); break;
                    case 2: Diagnosis(ai); break;
                    default: Guidance(ai); break;
                }
            }
            else GUILayout.Label(machine.State + "   •   " + Steps[guide], body);
            GUILayout.EndArea();
            GUI.enabled = true;
            GUI.matrix = previous;
        }

        public enum MachineAction { Start, Stop, Emergency, Reset }

        public void Operate(MachineAction action)
        {
            var machine = placement.Machine;
            if (!machine) return;
            switch (action)
            {
                case MachineAction.Start: machine.StartMachine(); break;
                case MachineAction.Stop: machine.StopMachine(); break;
                case MachineAction.Emergency: machine.EmergencyStop(); break;
                case MachineAction.Reset: machine.ResetMachine(); choice = 0; severity = .75f; break;
            }
        }

        private void Controls(CncMachine machine, CncTelemetry sensors)
        {
            GUILayout.Label($"{machine.State}  /  {machine.CompletedCycles} cycles  /  setpoint {machine.CommandRpm:F0} RPM", body);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Start", button)) Operate(MachineAction.Start);
            if (GUILayout.Button("Stop", button)) Operate(MachineAction.Stop);
            Color color = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, .32f, .32f);
            if (GUILayout.Button("Emergency", button)) Operate(MachineAction.Emergency);
            GUI.backgroundColor = color;
            if (GUILayout.Button("Reset", button)) Operate(MachineAction.Reset);
            GUILayout.EndHorizontal();
            float rpm = GUILayout.HorizontalSlider(machine.CommandRpm, CncMachine.MinimumRpm, CncMachine.MaximumRpm, GUILayout.Height(27));
            if (!Mathf.Approximately(rpm, machine.CommandRpm)) machine.SetCommandRpm(rpm);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("‹", button, GUILayout.Width(44))) choice = (choice + 5) % 6;
            GUILayout.Label(CncTelemetryPanel.FaultNames[choice], body);
            if (GUILayout.Button("›", button, GUILayout.Width(44))) choice = (choice + 1) % 6;
            GUILayout.EndHorizontal();
            GUILayout.Label($"Injected truth: {CncTelemetryPanel.FaultNames[(int)sensors.Fault]}  /  {sensors.AppliedSeverity:P0} applied  /  set {severity:P0}", small);
            float next = GUILayout.HorizontalSlider(severity, 0, 1, GUILayout.Height(27));
            if (next != severity) { severity = next; sensors.SetSeverity(severity); }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Inject fault", button)) sensors.Inject((CncFault)choice, severity);
            if (GUILayout.Button("Clear fault", button)) sensors.ClearFault();
            if (GUILayout.Button("Move machine", button)) placement.RequestReposition();
            GUILayout.EndHorizontal();
        }

        private void Sensors(CncSensorSample r)
        {
            GUILayout.Label($"Rules: {r.OverallAlert}  •  Simulated live readings", body);
            Reading($"Temperature  {r.Temperature:F1} °C", r.TemperatureAlert);
            Reading($"Vibration  {r.Vibration:F2} mm/s", r.VibrationAlert);
            GUILayout.Label($"Actual spindle  {r.Rpm:F0} RPM  ·  Live", small);
            Reading($"Motor current  {r.Current:F1} A", r.CurrentAlert);
            Reading($"Tool wear  {r.Wear:F1} %", r.WearAlert);
            Reading($"Cutting force  {r.Force:F0} N", r.ForceAlert);
            Reading($"Coolant  {r.Coolant:F1} %", r.CoolantAlert);
        }

        private void Reading(string value, CncAlert level)
        {
            Color previous = GUI.contentColor;
            GUI.contentColor = level == CncAlert.Critical ? new Color(1,.45f,.45f) :
                level == CncAlert.Warning ? new Color(1,.78f,.4f) : new Color(.5f,1,.72f);
            GUILayout.Label(value + "  ·  " + level, small);
            GUI.contentColor = previous;
        }

        private void Diagnosis(CncLiveInference ai)
        {
            GUILayout.Label($"Trained model {ai.Version}  /  {ai.Availability}  /  {ai.History}/11 samples", body);
            GUILayout.Label(ai.Availability == "Available"
                ? $"Diagnosis: {CncTelemetryPanel.FaultNames[(int)ai.Prediction]}  ·  {ai.Confidence:P1}"
                : "Diagnosis unavailable", body);
            GUILayout.Label(ai.EarlyWarning.HasValue
                ? $"30 s simulated critical-condition estimate: {ai.EarlyWarning.Value:P1}" +
                  (ai.WarningActive ? "  ·  WARNING" : "") : "30 s simulated critical-condition estimate: —", small);
        }

        private void Guidance(CncLiveInference ai)
        {
            var hint = CncMaintenanceGuidance.For(ai.Prediction);
            GUILayout.Label(ai.Availability == "Available" ? $"Educational • {hint.component}: {hint.action}"
                : "Educational guidance awaits a trained prediction.", small);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(placement.ShowLabels ? "Hide labels" : "Show labels", button))
                placement.ShowLabels = !placement.ShowLabels;
            if (GUILayout.Button(placement.HideEnclosure ? "Show guard" : "Hide guard", button))
                placement.HideEnclosure = !placement.HideEnclosure;
            if (GUILayout.Button("Next demo step", button)) guide = (guide + 1) % Steps.Length;
            GUILayout.EndHorizontal();
            GUILayout.Label($"Guided demo {guide + 1}/{Steps.Length}  ·  {Steps[guide]}", small);
        }
    }
}
