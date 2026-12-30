using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static CncTwin.EditorTools.CncPlayModeVerification;
using Object = UnityEngine.Object;

namespace CncTwin.EditorTools
{
    internal static class CncTelemetryVerification
    {
        private enum Stage { WarmUp, BearingFault, Cooling, Reset, Overheat, Emergency }
        private static CncTelemetry telemetry;
        private static Dropdown scenario;
        private static Slider severity;
        private static Stage stage;
        private static float startTime;
        private static float hotTemperature;

        internal static void VerifyModel()
        {
            var settings = new CncSensorSettings { seed = 45 };
            var normal = new CncSensorModel(settings);
            var repeat = new CncSensorModel(settings);
            var heat = new CncSensorModel(settings);
            var bearing = new CncSensorModel(settings);
            var wear = new CncSensorModel(settings);
            var motor = new CncSensorModel(settings);
            var coolant = new CncSensorModel(settings);
            heat.Inject(CncFault.SpindleOverheating, 0.95f);
            bearing.Inject(CncFault.BearingDegradation, 0.95f);
            wear.Inject(CncFault.ExcessiveToolWear, 0.95f);
            motor.Inject(CncFault.MotorOverload, 0.95f);
            coolant.Inject(CncFault.LowCoolant, 0.95f);
            var models = new[] { normal, repeat, heat, bearing, wear, motor, coolant };
            for (int tick = 0; tick < 520; tick++)
            {
                foreach (var model in models)
                    model.Step(3900f, 0.73f);
                Require(normal.Reading.Temperature == repeat.Reading.Temperature &&
                    normal.Reading.Current == repeat.Reading.Current && normal.Reading.Force == repeat.Reading.Force &&
                    normal.Reading.Vibration == repeat.Reading.Vibration, "Seeded sensor readings differ.");
                if (tick == 0)
                    Require(heat.AppliedSeverity > 0f && heat.AppliedSeverity < 0.02f, "Fault onset must be gradual.");
            }
            var baseline = normal.Reading;
            Require(baseline.Wear > settings.initialWearPercent && baseline.Coolant < settings.initialCoolantPercent &&
                baseline.Temperature > settings.ambientC + 12f && baseline.Force > 100f, "Normal loaded response.");
            Require(heat.Reading.Temperature > baseline.Temperature + 30f, "Overheat response.");
            Require(bearing.Reading.Vibration > baseline.Vibration + 5f, "Bearing vibration response.");
            Require(wear.Reading.Wear > baseline.Wear + 65f && wear.Reading.Force > baseline.Force + 140f,
                "Tool wear and force response.");
            Require(motor.Reading.Current > baseline.Current + 18f, "Motor overload current response.");
            Require(coolant.Reading.Coolant < 1f && coolant.Reading.Temperature > baseline.Temperature + 15f,
                "Coolant loss and thermal response.");
            for (int tick = 0; tick < 300; tick++)
                normal.Step(0f, 1f);
            Require(normal.Reading.Temperature < baseline.Temperature - 9f && normal.Reading.Rpm == 0f &&
                normal.Reading.Current == 0f && normal.Reading.Force == 0f &&
                normal.Reading.Wear == baseline.Wear, "Stopped cooling and retained wear.");
            var warning = new CncSensorSample(61f, 3.6f, 2500f, 16f, 46f, 500f, 29f);
            Require(warning.TemperatureAlert == CncAlert.Warning && warning.VibrationAlert == CncAlert.Warning &&
                warning.CurrentAlert == CncAlert.Warning && warning.WearAlert == CncAlert.Warning &&
                warning.ForceAlert == CncAlert.Warning && warning.CoolantAlert == CncAlert.Warning &&
                warning.OverallAlert == CncAlert.Warning, "Warning thresholds.");
            Debug.Log("CNC_PHASE_03_MODEL Seeded noise, gradual onset, loaded response, cooling and five fault signatures verified.");
        }

        internal static void Begin()
        {
            telemetry = Object.FindFirstObjectByType<CncTelemetry>();
            Require(telemetry && Object.FindFirstObjectByType<CncTelemetryPanel>(), "Missing Phase 3 components.");
            scenario = Find<Dropdown>("FaultScenario");
            scenario.Show();
            Require(GameObject.Find("Dropdown List"), "Fault selector did not open its options.");
            scenario.Hide();
            severity = Find<Slider>("FaultSeveritySlider");
            Require(scenario.options.Count == 6, "Fault selector lacks a scenario.");

            for (int index = 1; index < scenario.options.Count; index++)
            {
                scenario.value = index;
                severity.value = 0.65f;
                Click("InjectFaultButton");
                Require(telemetry.Fault == (CncFault)index && Mathf.Approximately(telemetry.TargetSeverity, 0.65f) &&
                    telemetry.AppliedSeverity == 0f, $"Injection control for scenario {index}.");
                severity.value = 0.9f;
                Require(Mathf.Approximately(telemetry.TargetSeverity, 0.9f), "Active severity slider target.");
                Click("ClearFaultButton");
                Require(telemetry.Fault == CncFault.Normal && telemetry.AppliedSeverity == 0f &&
                    telemetry.TargetSeverity == 0f && scenario.value == 0, "Clear fault button.");
            }
            scenario.value = (int)CncFault.BearingDegradation;
            Click("InjectFaultButton");
            scenario.value = 0;
            Click("InjectFaultButton");
            Require(telemetry.Fault == CncFault.Normal, "Normal selection restores normal operation.");

            Find<Slider>("SpeedSlider").value = 3400f;
            Find<Button>("StartButton").onClick.Invoke();
            Require(telemetry.Machine.State == CncMachine.MachineState.Running, "Start for telemetry run.");
            Time.timeScale = 7f;
            startTime = Time.time;
            stage = Stage.WarmUp;
        }

        private static bool Ai => UnityEditor.SessionState.GetBool("CncPhase06", false);
        private static bool Dashboard => UnityEditor.SessionState.GetBool("CncPhase04", false);

        private static void VerifyDashboard()
        {
            var graph = Find<CncTrendGraph>("TrendPlot");
            Require(graph.GetComponent<CanvasRenderer>() && graph.Count > 100 && graph.Count <= CncTrendGraph.Capacity, "Live chart did not collect samples.");
            for (int i = 0; i < 7; i++)
            {
                Click("NextTrendButton");
                Require(graph.Sensor == (i + 1) % 7, "Trend sensor selection.");
            }
            Click("PreviousTrendButton");
            Require(graph.Sensor == 6, "Reverse trend selection.");
            Click("NextTrendButton");
            var view = Camera.main.GetComponent<CncCameraFraming>();
            Vector3 home = view.transform.position;
            view.Orbit(30);
            view.AdjustZoom(3);
            Require(Vector3.Distance(home, view.transform.position) > 1f && view.Zoom < 1f, "Camera orbit and zoom.");
            Click("ResetCameraButton");
            Require(view.transform.position == home && view.Zoom == 1f, "Reset-view control.");
            Require(Find<Text>("OperatingDuration").text != "00:00:00" &&
                Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("Machine started"), "Duration and start event.");
        }

        internal static bool Update()
        {
            float elapsed = Time.time - startTime;
            var value = telemetry.Reading;
            switch (stage)
            {
                case Stage.WarmUp:
                    if (elapsed < 35f || value.Force < 100f)
                        return false;

                    Require(value.Temperature > 34f && value.Rpm > 3300f && value.Current > 4f &&
                        value.Wear > 2.5f && value.Coolant < 94.8f && telemetry.Machine.CompletedCycles > 1,
                        "Live sensor channels did not respond to sustained machining.");
                    Require(value.OverallAlert == CncAlert.Normal &&
                        Find<Text>("SensorOverall").text == "NORMAL", "Expected a normal dashboard.");
                    if (Dashboard)
                    {
                        VerifyDashboard();
                        if (Ai) CncAiVerification.VerifyLive();
                        else
                        {
                            Capture("CNCPhase04-Normal-1920.png", 1920, 1080, true);
                            Capture("CNCPhase04-Normal-1366.png", 1366, 768, true);
                        }
                    }
                    else Capture("CNCPhase03-Normal.png", 1920, 1080, true);
                    scenario.value = (int)CncFault.BearingDegradation;
                    severity.value = 0.96f;
                    Click("InjectFaultButton");
                    startTime = Time.time;
                    stage = Stage.BearingFault;
                    return false;

                case Stage.BearingFault:
                    if (elapsed < 19f || value.Force < 100f)
                        return false;

                    Require(telemetry.AppliedSeverity > 0.9f && value.Vibration > 7f &&
                        Find<Text>("ActiveFault").text == "Bearing degradation" &&
                        Find<Text>("SensorOverall").text == "CRITICAL", "Live fault response and dashboard.");
                    if (Dashboard)
                    {
                        Require(Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("CRITICAL  Vibration"), "Critical event.");
                        Click("NextTrendButton");
                        if (!Ai)
                        {
                            Capture("CNCPhase04-Bearing-1024.png", 1024, 768, true);
                            Capture("CNCPhase04-Bearing-1920.png", 1920, 1080, true);
                        }
                        Click("PreviousTrendButton");
                    }
                    else
                    {
                        Capture("CNCPhase03-BearingFault.png", 1920, 1080, true);
                        Capture("CNCPhase03-BearingFault-4x3.png", 1024, 768, true);
                    }
                    hotTemperature = value.Temperature;
                    Click("StopButton");
                    startTime = Time.time;
                    stage = Stage.Cooling;
                    return false;

                case Stage.Cooling:
                    if (elapsed < 26f)
                        return false;

                    Require(value.Temperature < hotTemperature - 5f && value.Current == 0f && value.Force == 0f,
                        "Live sensor cooling after Stop.");
                    VerifyLiveCsv();
                    if (Dashboard)
                    {
                        Require(Find<CncTrendGraph>("TrendPlot").Count == CncTrendGraph.Capacity, "Chart ring did not remain bounded.");
                        Require(Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("RECOVERED  Vibration") &&
                            Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("Machine stopped"), "Recovery and stop events.");
                    }
                    Click("ResetButton");
                    if (Ai) CncAiVerification.VerifyReset();
                    Require(telemetry.Fault == CncFault.Normal && telemetry.AppliedSeverity == 0f &&
                        telemetry.Reading.Temperature == 24f && telemetry.Reading.Wear == 2f &&
                        telemetry.Reading.Coolant == 95f && telemetry.Machine.CompletedCycles == 0 &&
                        telemetry.Machine.AxisPositionMm == Vector3.zero &&
                        telemetry.Machine.State == CncMachine.MachineState.Stopped, "Extended CNC Reset.");
                    stage = Stage.Reset;
                    return false;

                case Stage.Reset:
                    Require(scenario.value == 0 && Mathf.Approximately(severity.value, 0.75f) &&
                        Find<Text>("ActiveFault").text == "Normal operation", "Fault controls did not reset.");
                    Debug.Log("CNC_PHASE_03_LIVE Fault selector, severity, inject, clear, readings, cooling, alerts and Reset verified.");
                    if (Ai) CncAiVerification.VerifyFixtures();
                    if (!Dashboard) return true;
                    Require(Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("Machine reset") &&
                        Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("Fault cleared"), "Reset and fault-clear events.");
                    Find<Slider>("SpeedSlider").value = 5500f;
                    Click("StartButton");
                    scenario.value = (int)CncFault.SpindleOverheating;
                    severity.value = 1f;
                    Click("InjectFaultButton");
                    startTime = Time.time;
                    stage = Stage.Overheat;
                    return false;

                case Stage.Overheat:
                    if (value.TemperatureAlert != CncAlert.Critical ||
                        !Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("CRITICAL  Temperature")) return false;
                    if (!Ai) Capture("CNCPhase04-Overheat.png", 1920, 1080, true);
                    Click("EmergencyButton");
                    stage = Stage.Emergency;
                    return false;

                case Stage.Emergency:
                    if (!Find<CncOperationsMonitor>("CNC Dashboard").HasEvent("Emergency activated")) return false;
                    Require(telemetry.Machine.State == CncMachine.MachineState.EmergencyLatched, "Emergency dashboard state.");
                    if (!Ai) Capture("CNCPhase04-Emergency.png", 1920, 1080, true);
                    Debug.Log("CNC_PHASE_04_LIVE Camera, chart selection, bounded history, event transitions and dashboard captures verified.");
                    return true;

                default:
                    throw new InvalidOperationException("Unexpected telemetry verification step.");
            }
        }

        private static void VerifyLiveCsv()
        {
            Require(!string.IsNullOrEmpty(telemetry.OutputDirectory), "Live logger did not open a session.");
            (int rows, var faults) = ValidatePairs(telemetry.OutputDirectory, 0.5d);
            Require(rows > 100 && faults.Contains(CncFault.Normal) && faults.Contains(CncFault.BearingDegradation),
                "Live session does not cover both states.");
            Debug.Log($"CNC_PHASE_03_LIVE_CSV {rows} matched readings and labels at {telemetry.OutputDirectory}");
        }

        internal static (int rows, CncFault[] faults) ValidatePairs(string directory, double sampleInterval)
        {
            using var features = OpenReader(Path.Combine(directory, "measurements.csv"));
            using var labels = OpenReader(Path.Combine(directory, "ground_truth.csv"));
            Require(features.ReadLine() == CncCsvSession.FeatureHeader && labels.ReadLine() == CncCsvSession.LabelHeader,
                "Unexpected CSV headers or label separation.");
            string previousSession = "";
            int previousIndex = -1;
            DateTime previousTime = default;
            var seen = new System.Collections.Generic.HashSet<string>();
            var faults = new System.Collections.Generic.HashSet<CncFault>();
            double[] minima = { 500, 0, 0, 0, 0, 0, 0, 0, 0 };
            double[] maxima = { 6000, 6000, 150, 20, 45, 100, 1200, 100, double.MaxValue };

            int rows = 0;
            while (features.ReadLine() is string featureLine)
            {
                rows++;
                string labelLine = labels.ReadLine();
                Require(labelLine != null, "Ground-truth CSV has too few rows.");
                string[] input = featureLine.Split(',');
                string[] label = labelLine.Split(',');
                Require(input.Length == 14 && label.Length == 4 && input[1] == label[0] && input[2] == label[1],
                    $"CSV pair mismatch at line {rows + 1}.");
                int index = int.Parse(input[2], CultureInfo.InvariantCulture);
                double elapsed = Parse(input[3]);
                var time = DateTime.ParseExact(input[0], "O", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                Require(time.Kind == DateTimeKind.Utc &&
                    Enum.TryParse(input[4], out CncMachine.MachineState _), "Invalid CSV timestamp or machine state.");
                if (input[1] != previousSession)
                {
                    Require(index == 0 && seen.Add(input[1]), "Duplicate or noncontiguous session.");
                    previousIndex = -1;
                }
                Require(index == previousIndex + 1 &&
                    Math.Abs(elapsed - index * sampleInterval) < 0.0011d &&
                    (index == 0 || Math.Abs((time - previousTime).TotalSeconds - sampleInterval) < 0.0011d),
                    "Invalid sample ordering or interval.");
                for (int field = 5; field < input.Length; field++)
                {
                    double value = Parse(input[field]);
                    Require(value >= minima[field - 5] && value <= maxima[field - 5], "CSV reading outside range.");
                }
                Require(Enum.TryParse(label[2], out CncFault fault), "Missing fault label.");
                double severity = Parse(label[3]);
                Require(severity >= 0 && severity <= 100 && (fault != CncFault.Normal || severity == 0),
                    "Invalid fault severity.");
                faults.Add(fault);
                previousSession = input[1];
                previousIndex = index;
                previousTime = time;
            }
            Require(rows > 0 && labels.ReadLine() == null, "CSV row counts differ or have no samples.");
            return (rows, faults.ToArray());
        }

        private static StreamReader OpenReader(string path) =>
            new(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));

        private static double Parse(string value) => double.Parse(value, CultureInfo.InvariantCulture);
    }
}
