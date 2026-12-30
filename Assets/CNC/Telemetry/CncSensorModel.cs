using System;
using UnityEngine;

namespace CncTwin
{
    public enum CncFault { Normal, SpindleOverheating, BearingDegradation, ExcessiveToolWear, MotorOverload, LowCoolant }
    public enum CncAlert { Normal, Warning, Critical }

    [Serializable]
    public sealed class CncSensorSettings
    {
        [Range(15f, 35f)] public float ambientC = 24f;
        [Range(0.5f, 1.25f)] public float materialLoad = 0.85f;
        [Range(0f, 40f)] public float initialWearPercent = 2f;
        [Range(40f, 100f)] public float initialCoolantPercent = 95f;
        [Min(0.1f)] public float heatTimeSeconds = 24f;
        [Min(0.1f)] public float coolTimeSeconds = 32f;
        [Min(0.1f)] public float faultRampSeconds = 14f;
        [Min(0f)] public float wearPerCutSecond = 0.12f;
        [Min(0f)] public float coolantPerCutSecond = 0.10f;
        [Range(0f, 3f)] public float noiseScale = 1f;
        public int seed = 314159;
    }

    public readonly struct CncSensorSample
    {
        public readonly float Temperature, Vibration, Rpm, Current, Wear, Force, Coolant;
        public CncSensorSample(float temperature, float vibration, float rpm, float current,
            float wear, float force, float coolant)
        {
            Temperature = temperature;
            Vibration = vibration;
            Rpm = rpm;
            Current = current;
            Wear = wear;
            Force = force;
            Coolant = coolant;
        }

        public CncAlert TemperatureAlert => Above(Temperature, 60f, 78f);
        public CncAlert VibrationAlert => Above(Vibration, 3.5f, 6f);
        public CncAlert CurrentAlert => Above(Current, 15f, 23f);
        public CncAlert WearAlert => Above(Wear, 45f, 75f);
        public CncAlert ForceAlert => Above(Force, 490f, 650f);
        public CncAlert CoolantAlert => Coolant <= 15f ? CncAlert.Critical : Coolant <= 30f ? CncAlert.Warning : CncAlert.Normal;

        public CncAlert OverallAlert => (CncAlert)Mathf.Max(
            Mathf.Max((int)TemperatureAlert, (int)VibrationAlert, (int)CurrentAlert),
            Mathf.Max((int)WearAlert, (int)ForceAlert, (int)CoolantAlert));

        private static CncAlert Above(float value, float warning, float critical) =>
            value >= critical ? CncAlert.Critical : value >= warning ? CncAlert.Warning : CncAlert.Normal;
    }

    // A deterministic process model. The inputs are supplied by the live machine or the dataset generator.
    public sealed class CncSensorModel
    {
        public const float StepSeconds = 0.1f;

        private readonly CncSensorSettings settings;
        private readonly float[] noise = new float[4];
        private System.Random random;
        private float temperature;
        private float wear;
        private float coolant;

        public CncFault Fault { get; private set; }
        public float TargetSeverity { get; private set; }
        public float AppliedSeverity { get; private set; }
        public CncSensorSample Reading { get; private set; }

        public CncSensorModel(CncSensorSettings settings)
        {
            this.settings = settings;
            Reset();
        }

        public void Reset()
        {
            random = new System.Random(settings.seed);
            Array.Clear(noise, 0, noise.Length);
            temperature = settings.ambientC;
            wear = settings.initialWearPercent;
            coolant = settings.initialCoolantPercent;
            ClearFault();
            Reading = new CncSensorSample(temperature, 0.06f, 0f, 0f, wear, 0f, coolant);
        }

        public void Inject(CncFault fault, float severity)
        {
            if (fault == CncFault.Normal)
            {
                ClearFault();
                return;
            }

            if (fault != Fault)
                AppliedSeverity = 0f;
            Fault = fault;
            SetSeverity(severity);
        }

        public void SetSeverity(float severity)
        {
            if (Fault != CncFault.Normal)
                TargetSeverity = Mathf.Clamp01(severity);
        }

        public void ClearFault()
        {
            Fault = CncFault.Normal;
            TargetSeverity = 0f;
            AppliedSeverity = 0f;
        }

        public void Step(float rpm, float engagement)
        {
            const float dt = StepSeconds;
            float speed = Mathf.Clamp01(rpm / CncMachine.MaximumRpm);
            bool spinning = rpm > 1f;
            float load = spinning ? Mathf.Clamp01(engagement) * settings.materialLoad : 0f;
            AppliedSeverity = Mathf.MoveTowards(AppliedSeverity, TargetSeverity,
                dt / Mathf.Max(dt, settings.faultRampSeconds));
            float overheat = Effect(CncFault.SpindleOverheating);
            float bearing = Effect(CncFault.BearingDegradation);
            float damagedTool = Effect(CncFault.ExcessiveToolWear);
            float overload = Effect(CncFault.MotorOverload);
            float leak = Effect(CncFault.LowCoolant);

            coolant = Mathf.Clamp(coolant - dt * (settings.coolantPerCutSecond * load + 4.5f * leak), 0f, 100f);
            float coolantDeficit = Mathf.Clamp01((50f - coolant) / 50f);
            wear = Mathf.Clamp(wear + dt * load * (settings.wearPerCutSecond * (0.55f + speed)
                * (1f + coolantDeficit) + 4f * damagedTool), 0f, 100f);
            float dullness = wear / 100f;

            float thermalTarget = settings.ambientC;
            if (spinning)
            {
                thermalTarget += 14f * speed + 22f * load + 52f * overheat + 11f * bearing
                    + 17f * overload + 34f * coolantDeficit * (0.35f + load) + 6f * dullness * load;
            }
            float timeConstant = spinning ? settings.heatTimeSeconds : settings.coolTimeSeconds;
            temperature += (thermalTarget - temperature) * (1f - Mathf.Exp(-dt / Mathf.Max(dt, timeConstant)));

            float vibration = spinning ? 0.35f + 1.25f * speed + 1.35f * load + 7.2f * bearing
                + 3.8f * dullness * load + 0.9f * overload : 0.06f;
            float current = spinning ? 2f + 6f * speed + 8f * load + 24f * overload
                + 3f * bearing + 4f * dullness * load : 0f;
            float force = load * (145f + 230f * speed + 480f * dullness + 55f * coolantDeficit);
            float measuredTemperature = Mathf.Clamp(temperature + Jitter(0, 0.55f), 0f, 150f);
            float measuredVibration = Mathf.Clamp(vibration + Jitter(1, spinning ? 0.23f : 0.025f), 0f, 20f);
            float measuredCurrent = Mathf.Clamp(current + Jitter(2, spinning ? 0.38f : 0f), 0f, 45f);
            float measuredForce = Mathf.Clamp(force + Jitter(3, load * 16f), 0f, 1200f);

            Reading = new CncSensorSample(measuredTemperature, measuredVibration, rpm, measuredCurrent,
                wear, measuredForce, coolant);
        }

        private float Effect(CncFault fault) => Fault == fault ? AppliedSeverity : 0f;

        private float Jitter(int channel, float amplitude)
        {
            float innovation = (float)(random.NextDouble() * 2d - 1d);
            noise[channel] = noise[channel] * 0.69f + innovation * 0.31f;
            return noise[channel] * amplitude * settings.noiseScale;
        }
    }
}
