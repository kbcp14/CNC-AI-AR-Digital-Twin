using System;
using System.IO;
using UnityEngine;

namespace CncTwin
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CncMachine))]
    [DisallowMultipleComponent]
    public sealed class CncTelemetry : MonoBehaviour
    {
        [SerializeField] private CncSensorSettings settings = new();
        [SerializeField] private bool logDuringPlay = true;
        [SerializeField, Min(0.1f)] private float sampleIntervalSeconds = 0.5f;

        private CncMachine machine;
        private CncCsvSession csv;
        private CncSensorModel model;
        private double stepBacklog;
        private int ticks;
        private int intervalTicks;

        public CncSensorSample Reading => model.Reading;
        public CncFault Fault => model.Fault;
        public float TargetSeverity => model.TargetSeverity;
        public float AppliedSeverity => model.AppliedSeverity;
        public CncMachine Machine => machine;
        public string OutputDirectory { get; private set; }
        public string SessionId { get; private set; }
        public event Action<CncSensorSample, float, int> InferenceSample;

        private void Awake()
        {
            machine = GetComponent<CncMachine>();
            model = new CncSensorModel(settings);
            intervalTicks = Mathf.Max(1, Mathf.RoundToInt(sampleIntervalSeconds / CncSensorModel.StepSeconds));
        }

        private void OnEnable()
        {
            machine.ResetPerformed += ResetSensors;
        }

        private void Start()
        {
            SessionId = "live-" + Guid.NewGuid().ToString("N");
            if (!logDuringPlay)
                return;

            string id = SessionId;
            OutputDirectory = Path.Combine(Application.persistentDataPath, "CncTelemetry", id);
            try
            {
                csv = new CncCsvSession(OutputDirectory);
                csv.BeginSession(id, DateTime.UtcNow);
                Record();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                LogFailure(error);
            }
        }

        private void LateUpdate()
        {
            stepBacklog += Time.deltaTime;
            while (stepBacklog + 1e-7 >= CncSensorModel.StepSeconds)
            {
                stepBacklog -= CncSensorModel.StepSeconds;
                model.Step(machine.SpindleRpm, machine.CuttingEngagement);
                ticks++;
                if (csv != null && ticks % intervalTicks == 0)
                    Record();
                if (ticks % 5 == 0)
                    InferenceSample?.Invoke(Reading, machine.CommandRpm,
                        csv != null && ticks % intervalTicks == 0 ? ticks / intervalTicks : -1);
            }
        }

        public void Inject(CncFault fault, float severity) => model.Inject(fault, severity);
        public void SetSeverity(float severity) => model.SetSeverity(severity);
        public void ClearFault() => model.ClearFault();

        private void ResetSensors()
        {
            model.Reset();
            // Skip this frame's sensor update so the exact reset baseline can be displayed.
            stepBacklog = -Time.deltaTime;
        }

        private void Record()
        {
            try
            {
                csv.Write(ticks * (double)CncSensorModel.StepSeconds, machine.State, machine.CommandRpm,
                    machine.CompletedCycles, model);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                LogFailure(error);
            }
        }

        private void LogFailure(Exception error)
        {
            Debug.LogError($"CNC telemetry CSV logging stopped: {error.Message}", this);
            CloseLog();
        }

        private void OnDisable()
        {
            machine.ResetPerformed -= ResetSensors;
        }

        private void OnDestroy() => CloseLog();

        private void CloseLog()
        {
            var writer = csv;
            csv = null;
            if (writer == null)
                return;

            try { writer.Dispose(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"CNC telemetry CSV close failed: {error.Message}", this);
            }
        }
    }
}
