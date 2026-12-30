using System;
using UnityEngine;

namespace CncTwin
{
    [DisallowMultipleComponent]
    public sealed class CncMachine : MonoBehaviour
    {
        public enum MachineState { Stopped, Running, EmergencyLatched, Fault }

        public const float MinimumRpm = 500f;
        public const float MaximumRpm = 6000f;
        public const float DefaultRpm = 2400f;
        public const float AccelerationRpmPerSecond = 2400f;
        public static readonly Vector3 MinimumTravelMm = new(-70f, -40f, -75f);
        public static readonly Vector3 MaximumTravelMm = new(70f, 40f, 0f);

        private const float UnitsPerMillimetre = 0.01f;
        public const float CycleDuration = 9f;

        private static readonly (float time, Vector3 position)[] Cycle =
        {
            (0f, Vector3.zero),
            (1.2f, new Vector3(-55f, -26f, 0f)),
            (2.5f, new Vector3(-55f, -26f, -72f)),
            (4.1f, new Vector3(55f, -26f, -72f)),
            (5f, new Vector3(55f, 26f, -72f)),
            (6.6f, new Vector3(-55f, 26f, -72f)),
            (7.7f, new Vector3(-55f, 26f, 0f)),
            (CycleDuration, Vector3.zero)
        };

        [SerializeField] private Transform xTable;
        [SerializeField] private Transform ySaddle;
        [SerializeField] private Transform zHead;
        [SerializeField] private Transform spindleRotor;
        [SerializeField] private Renderer statusLamp;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock lampProperties;
        private Vector3 xHome;
        private Vector3 yHome;
        private Vector3 zHome;
        private Quaternion rotorHome;
        private float cycleTime;
        private bool configured;

        public MachineState State { get; private set; }
        public float CommandRpm { get; private set; } = DefaultRpm;
        public float SpindleRpm { get; private set; }
        public int CompletedCycles { get; private set; }
        public Vector3 AxisPositionMm { get; private set; }

        public event Action ResetPerformed;

        public float CuttingEngagement => State == MachineState.Running && Mathf.Approximately(SpindleRpm, CommandRpm)
            ? EngagementAt(cycleTime) : 0f;

        public static float EngagementAt(float phase)
        {
            if (phase < 2.15f || phase > 6.8f)
                return 0f;

            float contact = Mathf.InverseLerp(2.15f, 2.5f, phase) * (1f - Mathf.InverseLerp(6.6f, 6.8f, phase));
            return contact * (0.83f + 0.17f * Mathf.Sin((phase - 2.5f) * 3.8f));
        }

        public void Configure(Transform table, Transform saddle, Transform head, Transform rotor, Renderer lamp)
        {
            xTable = table;
            ySaddle = saddle;
            zHead = head;
            spindleRotor = rotor;
            statusLamp = lamp;
        }

        private void Awake()
        {
            configured = xTable && ySaddle && zHead && spindleRotor && statusLamp;
            if (!configured)
            {
                State = MachineState.Fault;
                Debug.LogError("CNC machine is missing a motion or status-lamp reference.", this);
                return;
            }

            xHome = xTable.localPosition;
            yHome = ySaddle.localPosition;
            zHome = zHead.localPosition;
            rotorHome = spindleRotor.localRotation;
            lampProperties = new MaterialPropertyBlock();
            RefreshLamp();
        }

        private void Update()
        {
            if (State != MachineState.Running)
                return;

            float delta = Time.deltaTime;
            SpindleRpm = Mathf.MoveTowards(SpindleRpm, CommandRpm, AccelerationRpmPerSecond * delta);
            // The modeled head, spindle shaft and tool are vertical in their local Y axis.
            spindleRotor.Rotate(Vector3.up, SpindleRpm * 6f * delta, Space.Self);

            // Hold the feed while the spindle ramps up from rest or an RPM change.
            if (!Mathf.Approximately(SpindleRpm, CommandRpm))
                return;

            cycleTime += delta;
            if (cycleTime >= CycleDuration)
            {
                int finished = Mathf.FloorToInt(cycleTime / CycleDuration);
                CompletedCycles += finished;
                cycleTime -= finished * CycleDuration;
            }

            for (int index = 1; index < Cycle.Length; index++)
            {
                var next = Cycle[index];
                if (cycleTime > next.time)
                    continue;

                var previous = Cycle[index - 1];
                float progress = Mathf.InverseLerp(previous.time, next.time, cycleTime);
                ApplyPosition(Vector3.Lerp(previous.position, next.position, Mathf.SmoothStep(0f, 1f, progress)));
                return;
            }
        }

        public void StartMachine()
        {
            if (State == MachineState.Stopped)
                SetState(MachineState.Running);
        }

        public void StopMachine()
        {
            if (State == MachineState.Running)
                SetState(MachineState.Stopped);
        }

        public void EmergencyStop()
        {
            SetState(MachineState.EmergencyLatched);
        }

        public void ReportSimulatedFault()
        {
            if (State != MachineState.EmergencyLatched)
                SetState(MachineState.Fault);
        }

        public void ResetMachine()
        {
            if (!configured)
            {
                SetState(MachineState.Fault);
                return;
            }

            CommandRpm = DefaultRpm;
            CompletedCycles = 0;
            cycleTime = 0f;
            spindleRotor.localRotation = rotorHome;
            ApplyPosition(Vector3.zero);
            SetState(MachineState.Stopped);
            ResetPerformed?.Invoke();
        }

        public void SetCommandRpm(float rpm)
        {
            if (State == MachineState.EmergencyLatched || State == MachineState.Fault ||
                float.IsNaN(rpm) || float.IsInfinity(rpm))
                return;

            CommandRpm = Mathf.Clamp(rpm, MinimumRpm, MaximumRpm);
        }

        private void ApplyPosition(Vector3 position)
        {
            AxisPositionMm = Vector3.Max(MinimumTravelMm, Vector3.Min(position, MaximumTravelMm));
            // CNC X/Y are horizontal. CNC Z maps to Unity's vertical Y.
            xTable.localPosition = xHome + Vector3.right * (AxisPositionMm.x * UnitsPerMillimetre);
            ySaddle.localPosition = yHome + Vector3.forward * (AxisPositionMm.y * UnitsPerMillimetre);
            zHead.localPosition = zHome + Vector3.up * (AxisPositionMm.z * UnitsPerMillimetre);
        }

        private void SetState(MachineState next)
        {
            if (next != MachineState.Running)
                SpindleRpm = 0f;

            State = next;
            RefreshLamp();
        }

        private void RefreshLamp()
        {
            if (!configured)
                return;

            Color colour = State switch
            {
                MachineState.Running => new Color(0.07f, 0.9f, 0.40f),
                MachineState.Stopped => new Color(1f, 0.53f, 0.07f),
                _ => new Color(1f, 0.09f, 0.10f)
            };
            statusLamp.GetPropertyBlock(lampProperties);
            lampProperties.SetColor(BaseColor, colour);
            lampProperties.SetColor(EmissionColor, colour * 0.65f);
            statusLamp.SetPropertyBlock(lampProperties);
        }
    }
}
