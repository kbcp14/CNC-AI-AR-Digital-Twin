using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace CncTwin
{
    [RequireComponent(typeof(CncTelemetry))]
    public sealed class CncLiveInference : MonoBehaviour
    {
        [SerializeField, Min(1)] private int samplesPerInference = 1;
        private readonly CncFeatureWindow window = new();
        private readonly double[] inputs = new double[8], probabilities = new double[6];
        private readonly float[] features = new float[45];
        private CncTelemetry telemetry;
        private CncTrainedModels models;
        private StreamWriter log;
        private int samples, criticalRun;
        private bool criticalSeen, logFailed;
        public string Availability { get; private set; } = "Warming up";
        public string Version => models?.version ?? "—";
        public CncFault Prediction { get; private set; }
        public double Confidence { get; private set; }
        public double? EarlyWarning { get; private set; }
        public bool WarningActive => EarlyWarning.HasValue && EarlyWarning.Value >= models.threshold;
        public double Milliseconds { get; private set; }
        public DateTime Timestamp { get; private set; }
        public int History => window.Count;
        public string LogPath { get; private set; }
        public event Action Updated;

        private void Awake()
        {
            telemetry = GetComponent<CncTelemetry>();
            try { models = CncTrainedModels.Load(Resources.Load<TextAsset>("CncTrainedModels")); }
            catch (Exception) { Availability = "Model unavailable"; }
        }

        private void OnEnable()
        {
            telemetry.InferenceSample += OnSample;
            telemetry.Machine.ResetPerformed += Clear;
            Clear();
        }

        private void OnDisable()
        {
            if (telemetry)
            {
                telemetry.InferenceSample -= OnSample;
                telemetry.Machine.ResetPerformed -= Clear;
            }
            log?.Dispose();
            log = null;
        }

        public void Clear()
        {
            window.Clear();
            samples = criticalRun = 0;
            criticalSeen = false;
            SetUnavailable(models == null ? "Model unavailable" : "Warming up");
        }

        private void SetUnavailable(string reason)
        {
            Availability = reason;
            Prediction = CncFault.Normal;
            Confidence = Milliseconds = 0;
            EarlyWarning = null;
            Timestamp = default;
            Updated?.Invoke();
        }

        private void OnSample(CncSensorSample sample, float command, int index)
        {
            inputs[0] = sample.Temperature; inputs[1] = sample.Vibration; inputs[2] = sample.Rpm;
            inputs[3] = command; inputs[4] = sample.Current; inputs[5] = sample.Wear;
            inputs[6] = sample.Force; inputs[7] = sample.Coolant;
            Feed(inputs, 0, index, true);
        }

        // Both live and replay inputs use the same causal window and model.
        public void Feed(double[] values, int offset, int index, bool record = false)
        {
            if (models == null) { if (record) Write(index); return; }
            if (!window.Push(values, offset))
            {
                samples = criticalRun = 0;
                SetUnavailable("Invalid sensor input");
                if (record) Write(index);
                return;
            }
            bool critical = values[offset] >= 78 || values[offset + 1] >= 6 || values[offset + 4] >= 23 ||
                values[offset + 5] >= 75 || values[offset + 6] >= 650 || values[offset + 7] <= 15;
            criticalRun = critical ? Math.Min(criticalRun + 1, 4) : 0;
            criticalSeen |= criticalRun == 4;
            samples++;
            if (window.Count < CncFeatureWindow.Length)
            {
                SetUnavailable("Warming up");
                if (record) Write(index);
                return;
            }
            if ((samples - CncFeatureWindow.Length) % Math.Max(1, samplesPerInference) != 0)
            {
                if (critical && EarlyWarning.HasValue) { EarlyWarning = null; Updated?.Invoke(); }
                return;
            }

            long start = Stopwatch.GetTimestamp();
            try
            {
                window.Extract(features);
                int label = models.Predict(features, probabilities, out double early);
                Prediction = Enum.Parse<CncFault>(models.labels[label]);
                Confidence = probabilities[label];
                EarlyWarning = critical || criticalSeen ? null : early;
                Milliseconds = (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
                Timestamp = DateTime.UtcNow;
                Availability = "Available";
                Updated?.Invoke();
            }
            catch (Exception) { SetUnavailable("Inference unavailable"); }
            if (record) Write(index);
        }

        private void Write(int index)
        {
            if (logFailed || string.IsNullOrEmpty(telemetry.OutputDirectory)) return;
            try
            {
                if (log == null)
                {
                    Directory.CreateDirectory(telemetry.OutputDirectory);
                    LogPath = Path.Combine(telemetry.OutputDirectory, "ai_predictions.csv");
                    bool exists = File.Exists(LogPath);
                    log = new StreamWriter(LogPath, true) { AutoFlush = true };
                    if (!exists) log.WriteLine("timestamp_utc,session_id,sample_index,predicted_class,model_probability,early_warning_probability,inference_ms,model_version,availability");
                }
                bool available = Availability == "Available";
                string confidence = available ? Confidence.ToString("F8", CultureInfo.InvariantCulture) : "";
                string early = EarlyWarning?.ToString("F8", CultureInfo.InvariantCulture) ?? "";
                string sampleIndex = index >= 0 ? index.ToString(CultureInfo.InvariantCulture) : "";
                string timing = available ? Milliseconds.ToString("F6", CultureInfo.InvariantCulture) : "";
                log.WriteLine(FormattableString.Invariant(
                    $"{DateTime.UtcNow:O},{telemetry.SessionId},{sampleIndex},{(available ? Prediction.ToString() : "")},{confidence},{early},{timing},{Version},{Availability}"));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                logFailed = true;
                Debug.LogWarning("AI prediction log unavailable: " + error.Message, this);
            }
        }
    }
}
