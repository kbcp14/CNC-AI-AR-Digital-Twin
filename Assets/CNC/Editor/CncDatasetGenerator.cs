using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace CncTwin.EditorTools
{
    public static class CncDatasetGenerator
    {
        private const string ManifestHeader =
            "session_id,planned_fault,seed,ambient_c,material_load,initial_wear_pct,initial_coolant_pct,rpm_a,rpm_b,rpm_c,injection_elapsed_s,target_severity_pct,sample_interval_s,duration_s";

        // Batch entry point. Use a new output directory for each dataset.
        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            Generate(
                ReadOption(args, "-cncOutput", Path.Combine("SampleData", "CNCPhase03")),
                int.Parse(ReadOption(args, "-cncSessionsPerScenario", "5"), CultureInfo.InvariantCulture),
                int.Parse(ReadOption(args, "-cncSeed", "31073"), CultureInfo.InvariantCulture),
                double.Parse(ReadOption(args, "-cncSampleSeconds", "0.5"), CultureInfo.InvariantCulture),
                int.Parse(ReadOption(args, "-cncDurationSeconds", "180"), CultureInfo.InvariantCulture));
        }

        public static void Generate(string output, int sessionsPerScenario, int seed, double interval, int duration)
        {
            if (sessionsPerScenario < 1 || sessionsPerScenario > 1000)
                throw new ArgumentOutOfRangeException(nameof(sessionsPerScenario), "Expected 1 to 1000 sessions per scenario.");
            if (double.IsNaN(interval) || interval < 0.1d || interval > 10d || duration < 90 || duration > 3600)
                throw new ArgumentOutOfRangeException(nameof(interval), "Use a 0.1–10 second interval and a 90–3600 second session.");
            if (Directory.Exists(output) && Directory.GetFileSystemEntries(output).Length > 0)
                throw new IOException("The dataset output directory must be empty.");

            int stepPerSample = (int)Math.Round(interval * 10d);
            int totalSteps = duration * 10;
            var scenarios = (CncFault[])Enum.GetValues(typeof(CncFault));
            var epoch = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var random = new System.Random(seed);
            using var csv = new CncCsvSession(output);
            using var manifest = new StreamWriter(Path.Combine(output, "sessions.csv"));
            manifest.NewLine = "\n";
            manifest.WriteLine(ManifestHeader);

            for (int session = 0; session < scenarios.Length * sessionsPerScenario; session++)
            {
                var fault = scenarios[session % scenarios.Length];
                string id = $"sim-{seed:x8}-{session + 1:D4}";
                int sessionSeed = random.Next();
                var variation = new System.Random(sessionSeed);
                var settings = new CncSensorSettings
                {
                    seed = sessionSeed,
                    ambientC = Range(variation, 20f, 31f),
                    materialLoad = Range(variation, 0.62f, 1.13f),
                    initialWearPercent = Range(variation, 0f, 12f),
                    initialCoolantPercent = Range(variation, 77f, 100f),
                    heatTimeSeconds = Range(variation, 18f, 31f),
                    coolTimeSeconds = Range(variation, 25f, 42f),
                    faultRampSeconds = Range(variation, 9f, 25f),
                    noiseScale = Range(variation, 0.7f, 1.4f)
                };
                float rpmA = variation.Next(1700, 5501);
                float rpmB = variation.Next(1700, 5501);
                float rpmC = variation.Next(1700, 5501);
                float start = Range(variation, 2f, 6f);
                float pause = duration * Range(variation, 0.34f, 0.49f);
                float resume = pause + Range(variation, 7f, 18f);
                float changeSpeed = resume + Range(variation, 15f, 25f);
                float finish = duration - Range(variation, 7f, 13f);
                float injection = fault == CncFault.Normal ? -1f : duration * Range(variation, 0.16f, 0.42f);
                float severity = fault == CncFault.Normal ? 0f : Range(variation, 0.69f, 1f);

                csv.BeginSession(id, epoch.AddSeconds(session * (duration + 1d)));
                manifest.WriteLine(FormattableString.Invariant(
                    $"{id},{fault},{settings.seed},{settings.ambientC:F3},{settings.materialLoad:F3},{settings.initialWearPercent:F3},{settings.initialCoolantPercent:F3},{rpmA:F0},{rpmB:F0},{rpmC:F0},{injection:F3},{severity * 100f:F3},{stepPerSample / 10d:F1},{duration}"));
                var model = new CncSensorModel(settings);
                var state = CncMachine.MachineState.Stopped;
                float command = rpmA;
                float actual = 0f;
                float phase = 0f;
                int cycles = 0;
                csv.Write(0d, state, command, cycles, model);

                for (int step = 1; step <= totalSteps; step++)
                {
                    double elapsed = step / 10d;
                    if (injection >= 0f && elapsed >= injection && model.Fault == CncFault.Normal)
                        model.Inject(fault, severity);

                    bool running = elapsed >= start && (elapsed < pause || elapsed >= resume && elapsed < finish);
                    state = running ? CncMachine.MachineState.Running : CncMachine.MachineState.Stopped;
                    command = elapsed >= changeSpeed ? rpmC : elapsed >= resume ? rpmB : rpmA;
                    actual = running ? Mathf.MoveTowards(actual, command,
                        CncMachine.AccelerationRpmPerSecond * CncSensorModel.StepSeconds) : 0f;
                    float engagement = 0f;
                    if (running && Mathf.Approximately(actual, command))
                    {
                        phase += CncSensorModel.StepSeconds;
                        if (phase >= CncMachine.CycleDuration)
                        {
                            cycles++;
                            phase -= CncMachine.CycleDuration;
                        }
                        engagement = CncMachine.EngagementAt(phase);
                    }

                    model.Step(actual, engagement);
                    if (step % stepPerSample == 0)
                        csv.Write(elapsed, state, command, cycles, model);
                }
            }
            manifest.Flush();
            var verified = CncTelemetryVerification.ValidatePairs(output, stepPerSample / 10d);
            if (verified.rows != (totalSteps / stepPerSample + 1) * scenarios.Length * sessionsPerScenario ||
                verified.faults.Length != scenarios.Length)
                throw new InvalidDataException("Generated dataset coverage is incomplete.");
            Debug.Log($"CNC_PHASE_03_DATASET {scenarios.Length * sessionsPerScenario} sessions, {totalSteps / stepPerSample + 1} samples/session, {output}");
        }

        private static float Range(System.Random random, float min, float max) =>
            Mathf.Lerp(min, max, (float)random.NextDouble());

        private static string ReadOption(string[] args, string name, string fallback)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0)
                return fallback;
            if (index == args.Length - 1 || args[index + 1].StartsWith("-", StringComparison.Ordinal))
                throw new ArgumentException("Missing value for " + name);
            return args[index + 1];
        }
    }
}
