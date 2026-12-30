using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CncTwin
{
    public sealed class CncOperationsMonitor : MonoBehaviour
    {
        [SerializeField] private CncTelemetry telemetry;
        [SerializeField] private CncTrendGraph graph;
        [SerializeField] private Text trendTitle, scale, duration, events;
        [SerializeField] private Button previous, next, resetView;
        [SerializeField] private CncCameraFraming view;
        private readonly string[] journal = new string[64];
        private readonly CncAlert[] alerts = new CncAlert[6];
        private readonly StringBuilder journalText = new();
        private static readonly string[] Sensors = { "Temperature", "Vibration", "Current", "Tool wear", "Cutting force", "Coolant" };
        private readonly CncAlert[] pending = new CncAlert[6];
        private readonly int[] stableSamples = new int[6];
        private readonly float[] lastAlert = new float[6];
        private int head;
        public int EventCount { get; private set; }
        public int TotalEvents { get; private set; }
        public bool HasEvent(string message)
        {
            for (int i = 0; i < EventCount; i++)
                if (journal[i].Contains(message)) return true;
            return false;
        }

        private float clock, running, accumulator;
        private CncMachine.MachineState state;
        private CncFault fault;

        public void Configure(CncTelemetry source, CncTrendGraph chart, Text title, Text range,
            Text uptime, Text history, Button back, Button forward, Button reset, CncCameraFraming cameraView)
        {
            telemetry = source; graph = chart; trendTitle = title; scale = range; duration = uptime;
            events = history; previous = back; next = forward; resetView = reset; view = cameraView;
        }

        private void Start()
        {
            previous.onClick.AddListener(Previous);
            next.onClick.AddListener(Next);
            resetView.onClick.AddListener(view.ResetView);
            telemetry.Machine.ResetPerformed += OnReset;
            Select(0);
            Add("Dashboard online");
        }

        private void OnDestroy()
        {
            if (telemetry && telemetry.Machine)
                telemetry.Machine.ResetPerformed -= OnReset;
        }

        private void Previous() => Select(-1);
        private void Next() => Select(1);

        private void Select(int direction)
        {
            graph.Choose(direction);
            trendTitle.text = CncTrendGraph.Titles[graph.Sensor];
            scale.text = CncTrendGraph.Limits[graph.Sensor].ToString("G");
        }

        private void OnReset()
        {
            running = 0;
            state = CncMachine.MachineState.Stopped;
            Add("Machine reset");
            ObserveFault();
        }

        private void LateUpdate()
        {
            clock += Time.deltaTime;
            var current = telemetry.Machine.State;
            if (current == CncMachine.MachineState.Running) running += Time.deltaTime;
            if (current != state)
            {
                Add(current switch
                {
                    CncMachine.MachineState.Running => "Machine started",
                    CncMachine.MachineState.Stopped => "Machine stopped",
                    CncMachine.MachineState.EmergencyLatched => "Emergency activated",
                    _ => "Machine fault state"
                });
                state = current;
            }
            ObserveFault();

            accumulator += Time.deltaTime;
            if (accumulator < CncTrendGraph.Interval) return;
            var reading = telemetry.Reading;
            while (accumulator >= CncTrendGraph.Interval)
            {
                graph.Push(reading);
                accumulator -= CncTrendGraph.Interval;
            }

            duration.text = TimeSpan.FromSeconds(running).ToString(@"hh\:mm\:ss");
            Observe(0, reading.TemperatureAlert);
            Observe(1, reading.VibrationAlert);
            Observe(2, reading.CurrentAlert);
            Observe(3, reading.WearAlert);
            Observe(4, reading.ForceAlert);
            Observe(5, reading.CoolantAlert);
        }

        private void ObserveFault()
        {
            if (fault == telemetry.Fault) return;
            if (fault != CncFault.Normal) Add("Fault cleared: " + CncTelemetryPanel.FaultNames[(int)fault]);
            fault = telemetry.Fault;
            if (fault != CncFault.Normal) Add("Fault injected: " + CncTelemetryPanel.FaultNames[(int)fault]);
        }

        private void Observe(int index, CncAlert alert)
        {
            if (pending[index] != alert)
            {
                pending[index] = alert;
                stableSamples[index] = 0;
            }
            stableSamples[index] = Mathf.Min(stableSamples[index] + 1, 3);
            if (alerts[index] == alert || stableSamples[index] < 3 ||
                (alert != CncAlert.Critical && clock - lastAlert[index] < 3f)) return;
            lastAlert[index] = clock;
            alerts[index] = alert;
            string status = alert == CncAlert.Normal ? "RECOVERED" : alert.ToString().ToUpperInvariant();
            Add(status + "  " + Sensors[index]);
        }

        private void Add(string message)
        {
            journal[head] = TimeSpan.FromSeconds(clock).ToString(@"hh\:mm\:ss") + "  " + message;
            head = (head + 1) % journal.Length;
            EventCount = Mathf.Min(EventCount + 1, journal.Length);
            TotalEvents++;
            journalText.Clear();
            for (int i = 0; i < Mathf.Min(5, EventCount); i++)
            {
                if (i > 0) journalText.AppendLine();
                journalText.Append(journal[(head - 1 - i + journal.Length) % journal.Length]);
            }
            events.text = journalText.ToString();
        }
    }
}
