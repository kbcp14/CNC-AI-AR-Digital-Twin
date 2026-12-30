using System;
using UnityEngine;

namespace CncTwin
{
    public sealed class CncFeatureWindow
    {
        public const int Length = 11, Inputs = 8, Features = 45;
        public static readonly string[] Channels = { "temperature_c", "vibration_mm_s", "actual_rpm",
            "commanded_rpm", "motor_current_a", "tool_wear_pct", "cutting_force_n", "coolant_pct", "rpm_deviation" };
        private static readonly string[] Blocks = { "current", "mean", "std", "rate", "recent_rate" };
        private static readonly double[] Maxima = { 150, 20, 6000, 6000, 45, 100, 1200, 100 };
        private readonly double[,] ring = new double[Length, 9];
        private int head;
        public int Count { get; private set; }
        public static string Name(int feature) => Channels[feature % 9] + "_" + Blocks[feature / 9];
        public void Clear() { head = 0; Count = 0; }

        public bool Push(double[] values, int offset = 0)
        {
            if (values == null || offset < 0 || offset > values.Length - Inputs)
            {
                Clear();
                return false;
            }
            for (int i = 0; i < Inputs; i++)
            {
                double v = values[offset + i];
                if (double.IsNaN(v) || v < (i == 3 ? 500 : 0) || v > Maxima[i])
                {
                    Clear();
                    return false;
                }
            }
            for (int i = 0; i < Inputs; i++) ring[head, i] = values[offset + i];
            ring[head, 8] = values[offset + 3] - values[offset + 2];
            head = (head + 1) % Length;
            Count = Math.Min(Count + 1, Length);
            return true;
        }

        public bool Extract(float[] features)
        {
            if (Count != Length) return false;
            for (int i = 0; i < 9; i++)
            {
                double last = ring[(head + Length - 1) % Length, i];
                double sum = 0, variance = 0;
                for (int j = 0; j < Length; j++) sum += ring[(head + j) % Length, i];
                double mean = sum / Length;
                for (int j = 0; j < Length; j++)
                {
                    double diff = ring[(head + j) % Length, i] - mean;
                    variance += diff * diff;
                }
                features[i] = (float)last;
                features[9 + i] = (float)mean;
                features[18 + i] = (float)Math.Sqrt(variance / Length);
                features[27 + i] = (float)((last - ring[head, i]) / 5);
                features[36 + i] = (float)(last - ring[(head + Length - 3) % Length, i]);
            }
            return true;
        }
    }

    [Serializable]
    public sealed class CncTrainedModels
    {
        [Serializable] public sealed class Logistic
        {
            public double[] mean, scale, weights, intercept;
            private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
            public bool Valid(int outputs) =>
                mean?.Length == 45 && scale?.Length == 45 && weights?.Length == 45 * outputs &&
                intercept?.Length == outputs && Array.TrueForAll(mean, Finite) &&
                Array.TrueForAll(scale, v => Finite(v) && v > 0) && Array.TrueForAll(weights, Finite) &&
                Array.TrueForAll(intercept, Finite);

            public double Logit(float[] x, int output)
            {
                double result = intercept[output];
                for (int i = 0; i < 45; i++)
                {
                    // StandardScaler updates a float32 array in two operations.
                    float centered = (float)(x[i] - mean[i]);
                    float scaled = (float)(centered / scale[i]);
                    result += scaled * weights[output * 45 + i];
                }
                return result;
            }
        }

        public string version;
        public string[] labels, features;
        public double threshold;
        public Logistic diagnosis, warning;

        public static CncTrainedModels Load(TextAsset asset)
        {
            if (!asset) throw new InvalidOperationException("Model asset missing");
            var model = JsonUtility.FromJson<CncTrainedModels>(asset.text);
            if (model == null || string.IsNullOrWhiteSpace(model.version) ||
                model.labels?.Length != 6 || model.features?.Length != 45 ||
                !(model.threshold > 0 && model.threshold < 1) ||
                model.diagnosis == null || !model.diagnosis.Valid(6) ||
                model.warning == null || !model.warning.Valid(1))
                throw new InvalidOperationException("Invalid trained-model schema");
            for (int i = 0; i < 45; i++)
                if (model.features[i] != CncFeatureWindow.Name(i))
                    throw new InvalidOperationException("Feature order mismatch");
            var seen = new System.Collections.Generic.HashSet<CncFault>();
            foreach (string label in model.labels)
                if (!Enum.TryParse(label, out CncFault fault) || !Enum.IsDefined(typeof(CncFault), fault) || !seen.Add(fault))
                    throw new InvalidOperationException("Invalid model class order");
            return model;
        }

        public int Predict(float[] features, double[] probabilities, out double early)
        {
            int best = 0;
            for (int i = 0; i < 6; i++)
            {
                probabilities[i] = diagnosis.Logit(features, i);
                if (probabilities[i] > probabilities[best]) best = i;
            }
            double max = probabilities[best], total = 0;
            for (int i = 0; i < 6; i++) total += probabilities[i] = Math.Exp(probabilities[i] - max);
            for (int i = 0; i < 6; i++) probabilities[i] /= total;
            early = 1 / (1 + Math.Exp(-warning.Logit(features, 0)));
            return best;
        }
    }
}
