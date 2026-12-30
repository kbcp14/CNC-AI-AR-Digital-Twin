using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CncTwin
{
    public sealed class CncCsvSession : IDisposable
    {
        public const string FeatureHeader = "timestamp_utc,session_id,sample_index,elapsed_s,machine_state,commanded_rpm,actual_rpm,temperature_c,vibration_mm_s,motor_current_a,tool_wear_pct,cutting_force_n,coolant_pct,cycle_count";
        public const string LabelHeader = "session_id,sample_index,fault_ground_truth,fault_severity_pct";
        private readonly StreamWriter features;
        private readonly StreamWriter labels;
        private string sessionId;
        private DateTime epochUtc;
        private int sampleIndex;

        public CncCsvSession(string directory)
        {
            Directory.CreateDirectory(directory);
            features = Open(Path.Combine(directory, "measurements.csv"));
            try
            {
                labels = Open(Path.Combine(directory, "ground_truth.csv"));
                features.WriteLine(FeatureHeader);
                labels.WriteLine(LabelHeader);
            }
            catch
            {
                try { labels?.Dispose(); }
                finally { features.Dispose(); }
                throw;
            }
        }

        public void BeginSession(string id, DateTime timestamp)
        {
            sessionId = id;
            epochUtc = timestamp;
            sampleIndex = 0;
        }

        private static StreamWriter Open(string path) =>
            new(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false))
            { AutoFlush = true, NewLine = "\n" };

        public void Write(double elapsedSeconds, CncMachine.MachineState state, float commandedRpm, int cycles, CncSensorModel model)
        {
            var reading = model.Reading;
            string index = sampleIndex.ToString(CultureInfo.InvariantCulture);
            string timestamp = epochUtc.AddSeconds(elapsedSeconds).ToString("O", CultureInfo.InvariantCulture);
            features.WriteLine(FormattableString.Invariant(
                $"{timestamp},{sessionId},{index},{elapsedSeconds:F3},{state},{commandedRpm:F2},{reading.Rpm:F2},{reading.Temperature:F3},{reading.Vibration:F3},{reading.Current:F3},{reading.Wear:F3},{reading.Force:F3},{reading.Coolant:F3},{cycles}"));
            labels.WriteLine(FormattableString.Invariant($"{sessionId},{index},{model.Fault},{model.AppliedSeverity * 100f:F3}"));
            sampleIndex++;
        }

        public void Dispose()
        {
            try { labels.Dispose(); }
            finally { features.Dispose(); }
        }
    }
}
