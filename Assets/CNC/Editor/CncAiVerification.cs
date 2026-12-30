using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static CncTwin.EditorTools.CncPlayModeVerification;

namespace CncTwin.EditorTools
{
    public static class CncAiVerification
    {
        [Serializable] private sealed class Fixture
        {
            public string name;
            public double[] samples, diagnosis;
            public float[] features;
            public double warning;
        }

        [Serializable] private sealed class Fixtures { public Fixture[] cases; }

        private static Fixtures ReadFixtures() => JsonUtility.FromJson<Fixtures>(
            AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/CNC/Editor/CncHeldOutParity.json").text);

        public static void VerifyParity()
        {
            var model = CncTrainedModels.Load(Resources.Load<TextAsset>("CncTrainedModels"));
            var x = new float[45];
            var output = new double[6];
            var window = new CncFeatureWindow();
            double maxFeature = 0, maxOutput = 0, maxEarly = 0;
            var fixtures = ReadFixtures();
            bool missingRejected = false;
            try { CncTrainedModels.Load(null); }
            catch (InvalidOperationException) { missingRejected = true; }
            Require(missingRejected, "Missing model validation.");
            foreach (var item in fixtures.cases)
            {
                window.Clear();
                for (int i = 0; i < 11; i++)
                {
                    Require(window.Push(item.samples, i * 8), "Fixture inputs invalid.");
                    Require(window.Extract(x) == (i == 10), "Warmup count mismatch.");
                }
                for (int i = 0; i < x.Length; i++)
                    maxFeature = Math.Max(maxFeature, Math.Abs(x[i] - item.features[i]));
                int best = model.Predict(x, output, out double warning);
                Require(best == Array.IndexOf(item.diagnosis, item.diagnosis.Max()), "Classification parity label.");
                if (item.name != "EarlyWarning") Require(model.labels[best] == item.name, "Incorrect fixture diagnosis.");
                for (int i = 0; i < output.Length; i++)
                    maxOutput = Math.Max(maxOutput, Math.Abs(output[i] - item.diagnosis[i]));
                maxEarly = Math.Max(maxEarly, Math.Abs(warning - item.warning));
            }
            var invalid = (double[])fixtures.cases[0].samples.Clone();
            invalid[0] = double.NaN;
            Require(!window.Push(invalid) && !window.Extract(x), "Invalid sample must clear history.");
            Require(maxFeature < 0.0002 && maxOutput < 0.00001 && maxEarly < 0.00001, "Python feature/probability parity.");
            Debug.Log(FormattableString.Invariant($"CNC_PHASE_06_PARITY {fixtures.cases.Length} cases; feature max={maxFeature:G8}; diagnosis max={maxOutput:G8}; warning max={maxEarly:G8}"));
        }

        public static void VerifyLive()
        {
            var ai = UnityEngine.Object.FindFirstObjectByType<CncLiveInference>();
            Require(ai && ai.Availability == "Available" && ai.History == 11, "Live model output unavailable.");
            Require(ai.Timestamp != default && File.Exists(ai.LogPath), "Prediction timestamp or CSV missing.");
            string[] lines;
            using (var stream = new FileStream(ai.LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream)) lines = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Require(lines.Length > 20 && lines[0].Contains("sample_index") && lines.Any(line => line.EndsWith(",Available\r")),
                "Prediction CSV size or schema.");
            Debug.Log(FormattableString.Invariant($"CNC_PHASE_06_LIVE {ai.Prediction}, {ai.Milliseconds:F4} ms, {lines.Length - 1} CSV rows"));
            Capture("CNCPhase06-Live-1920.png", 1920, 1080, true);
            Capture("CNCPhase06-Live-1366.png", 1366, 768, true);
            Capture("CNCPhase06-Live-1024.png", 1024, 768, true);
        }

        public static void VerifyReset()
        {
            var ai = UnityEngine.Object.FindFirstObjectByType<CncLiveInference>();
            var highlight = UnityEngine.Object.FindFirstObjectByType<CncFaultHighlight>();
            Require(ai.History == 0 && ai.Timestamp == default && ai.Availability == "Warming up" &&
                highlight.Highlighted == CncFault.Normal && !ai.EarlyWarning.HasValue, "Stale AI immediately after machine reset.");
        }

        public static void VerifyFixtures()
        {
            var ai = UnityEngine.Object.FindFirstObjectByType<CncLiveInference>();
            var highlight = UnityEngine.Object.FindFirstObjectByType<CncFaultHighlight>();
            Require(ai.History < 11 && ai.Timestamp == default && ai.Availability == "Warming up" &&
                highlight.Highlighted == CncFault.Normal && !ai.EarlyWarning.HasValue, "Stale AI after machine reset.");
            var banner = Find<Text>("AI Title");
            string liveBanner = banner.text;
            banner.text = "TRAINED AI · HELD-OUT SENSOR REPLAY";
            foreach (var item in ReadFixtures().cases)
            {
                ai.Clear();
                for (int repetition = 0; repetition < 2; repetition++)
                    for (int i = 0; i < 11; i++) ai.Feed(item.samples, i * 8, -1);
                Require(ai.Availability == "Available", "Fixture inference unavailable.");
                if (item.name != "EarlyWarning")
                {
                    Require(ai.Prediction.ToString() == item.name && highlight.Highlighted == ai.Prediction,
                        "AI fixture prediction or stabilized highlight mismatch: " + item.name);
                    Require(Find<Text>("AI Details").text.Contains(CncMaintenanceGuidance.For(ai.Prediction).component),
                        "Maintenance component label.");
                }
                else
                    Require(ai.WarningActive && ai.EarlyWarning.HasValue, "Expected early warning alert.");
                Capture("CNCPhase06-" + item.name + ".png", 1920, 1080, true);
                Debug.Log(FormattableString.Invariant($"CNC_PHASE_06_CASE {item.name}: {ai.Confidence:P2}; {ai.Milliseconds:F4} ms"));
            }
            banner.text = liveBanner;
            var invalid = new double[8];
            invalid[0] = double.PositiveInfinity;
            ai.Feed(invalid, 0, -1);
            Require(ai.Availability == "Invalid sensor input" && ai.History == 0 &&
                highlight.Highlighted == CncFault.Normal, "Invalid input handling.");
            ai.Clear();
        }
    }
}
