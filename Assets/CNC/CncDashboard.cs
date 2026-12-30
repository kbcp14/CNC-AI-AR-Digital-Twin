using UnityEngine;
using UnityEngine.UI;

namespace CncTwin
{
    [DisallowMultipleComponent]
    public sealed class CncDashboard : MonoBehaviour
    {
        [SerializeField] private CncMachine machine;
        [SerializeField] private Text status;
        [SerializeField] private Text commandedRpm;
        [SerializeField] private Text cycleCount;
        [SerializeField] private Text axes;
        [SerializeField] private Button start;
        [SerializeField] private Button stop;
        [SerializeField] private Button emergency;
        [SerializeField] private Button reset;
        [SerializeField] private Slider speed;

        private bool bound;

        public void Configure(CncMachine controller, Text stateText,
            Text setpointText, Text countText, Text axisText, Button startButton,
            Button stopButton, Button emergencyButton, Button resetButton, Slider speedSlider)
        {
            machine = controller;
            status = stateText;
            commandedRpm = setpointText;
            cycleCount = countText;
            axes = axisText;
            start = startButton;
            stop = stopButton;
            emergency = emergencyButton;
            reset = resetButton;
            speed = speedSlider;
        }

        private void OnEnable()
        {
            if (!(machine && status && commandedRpm && cycleCount && axes &&
                  start && stop && emergency && reset && speed))
            {
                Debug.LogError("CNC dashboard is missing one or more scene references.", this);
                enabled = false;
                return;
            }

            start.onClick.AddListener(machine.StartMachine);
            stop.onClick.AddListener(machine.StopMachine);
            emergency.onClick.AddListener(machine.EmergencyStop);
            reset.onClick.AddListener(machine.ResetMachine);
            speed.onValueChanged.AddListener(machine.SetCommandRpm);
            bound = true;
        }

        private void OnDisable()
        {
            if (!bound)
                return;

            start.onClick.RemoveListener(machine.StartMachine);
            stop.onClick.RemoveListener(machine.StopMachine);
            emergency.onClick.RemoveListener(machine.EmergencyStop);
            reset.onClick.RemoveListener(machine.ResetMachine);
            speed.onValueChanged.RemoveListener(machine.SetCommandRpm);
            bound = false;
        }

        private void LateUpdate()
        {
            var state = machine.State;
            status.text = state == CncMachine.MachineState.EmergencyLatched ? "EMERGENCY LATCHED" : state.ToString().ToUpperInvariant();
            status.color = state switch
            {
                CncMachine.MachineState.Running => new Color(0.33f, 0.97f, 0.66f),
                CncMachine.MachineState.Stopped => new Color(1f, 0.78f, 0.43f),
                _ => new Color(1f, 0.52f, 0.52f)
            };
            commandedRpm.text = $"{machine.CommandRpm:N0} RPM";
            cycleCount.text = $"{machine.CompletedCycles:N0}";
            var position = machine.AxisPositionMm;
            axes.text = $"X  {position.x,6:F1} mm\nY  {position.y,6:F1} mm\nZ  {position.z,6:F1} mm";

            start.interactable = state == CncMachine.MachineState.Stopped;
            stop.interactable = state == CncMachine.MachineState.Running;
            emergency.interactable = state != CncMachine.MachineState.EmergencyLatched;
            reset.interactable = true;
            speed.interactable = state is CncMachine.MachineState.Stopped or CncMachine.MachineState.Running;
            speed.SetValueWithoutNotify(machine.CommandRpm);
        }
    }
}
