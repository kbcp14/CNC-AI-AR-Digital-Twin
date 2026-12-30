using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CncTwin.EditorTools
{
    [InitializeOnLoad]
    public static class CncPlayModeVerification
    {
        private const string Key = "CncPhase02.Verification";
        private const string ConveyorScene = "Assets/Scenes/ConveyorDigitalTwin.unity";
        private enum Stage { SpinUp, HoldStopped, CompleteCycle, HoldEmergency, Reset, ResetRunning, Telemetry }

        private static readonly List<string> Errors = new();
        private static double deadline;
        private static double waitUntil;
        private static Stage stage;
        private static CncMachine machine;
        private static Transform rotor;
        private static Transform table;
        private static Transform saddle;
        private static Transform head;
        private static Vector3 tableHome;
        private static Vector3 saddleHome;
        private static Vector3 headHome;
        private static Quaternion rotorHome;
        private static Vector3 heldPosition;
        private static Quaternion heldRotation;
        private static bool movedX;
        private static bool movedY;
        private static bool movedZ;
        private static Slider speed;
        private static int sliderEvents;

        static CncPlayModeVerification()
        {
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        public static void RebuildAndRun()
        {
            Require(Application.isBatchMode && !EditorApplication.isPlaying, "Run from an idle batch editor.");
            CncSceneBuilder.Build();
            Run();
        }

        public static void Phase06()
        {
            CncAiVerification.VerifyParity();
            SessionState.SetBool("CncPhase06", true);
            Phase04();
        }

        public static void Phase04()
        {
            SessionState.SetBool("CncPhase04", true);
            Phase03();
        }

        public static void Phase03()
        {
            Require(Application.isBatchMode && !EditorApplication.isPlaying, "Run from an idle batch editor.");
            CncSceneBuilder.Build();
            CncTelemetryVerification.VerifyModel();
            SessionState.SetBool("CncPhase03", true);
            Run();
        }

        public static void Run()
        {
            Require(Application.isBatchMode && !EditorApplication.isPlaying, "Run from an idle batch editor.");
            SessionState.SetString(Key, "conveyor");
            EditorSceneManager.OpenScene(ConveyorScene, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            string run = SessionState.GetString(Key, "");
            if (string.IsNullOrEmpty(run))
                return;

            try
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    Application.logMessageReceived += RecordErrors;
                    Application.runInBackground = true;
                    deadline = EditorApplication.timeSinceStartup + 45d;
                    EditorApplication.update += VerifyFrame;
                }
                else if (state == PlayModeStateChange.EnteredEditMode)
                {
                    if (run == "cnc")
                    {
                        EditorSceneManager.OpenScene(CncSceneBuilder.ScenePath, OpenSceneMode.Single);
                        EditorApplication.EnterPlaymode();
                    }
                    else if (run == "done")
                    {
                        SessionState.EraseString(Key);
                        Debug.Log("CNC_PHASE_02_PASS All Play Mode checks executed.");
                        if (SessionState.GetBool("CncPhase03", false))
                        {
                            SessionState.EraseBool("CncPhase03");
                            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cncGenerate") >= 0)
                                CncDatasetGenerator.Run();
                            Debug.Log("CNC_PHASE_03_PASS All telemetry checks executed.");
                            if (SessionState.GetBool("CncPhase04", false))
                            {
                                SessionState.EraseBool("CncPhase04");
                                Debug.Log("CNC_PHASE_04_PASS Dashboard checks executed.");
                            }
                        }
                        if (SessionState.GetBool("CncPhase06", false)) Debug.Log("CNC_PHASE_06_PASS AI parity and Play Mode checks executed.");
                        EditorApplication.Exit(0);
                    }
                }
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void VerifyFrame()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "Timed out in Play Mode at " + stage);
                if (Time.frameCount < 3)
                    return;
                Require(Errors.Count == 0, string.Join("\n", Errors));
                if (SessionState.GetString(Key, "") == "conveyor")
                {
                    VerifyConveyor();
                    LeavePlayMode("cnc");
                    return;
                }

                if (!machine)
                    InitializeCnc();
                CheckTravel();
                VerifyCnc();
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void VerifyConveyor()
        {
            var legacy = ConveyorTwinData.Instance;
            Require(legacy && legacy.currentState == ConveyorTwinData.MachineState.Stopped, "Conveyor startup.");
            Click("StartButton");
            Require(legacy.IsConveyorOperational(), "Conveyor Start.");
            Click("StopButton");
            Require(legacy.currentState == ConveyorTwinData.MachineState.Stopped, "Conveyor Stop.");
            Click("EmergencyButton");
            Require(legacy.currentState == ConveyorTwinData.MachineState.EmergencyStopped, "Conveyor Emergency.");
            Find<Slider>("SpeedSlider").value = 2.3f;
            Click("ResetButton");
            Require(legacy.currentState == ConveyorTwinData.MachineState.Stopped &&
                Mathf.Approximately(legacy.conveyorSpeed, 0f), "Expected legacy Reset reproduction.");
            Debug.Log("CNC_PHASE_02_LEGACY Reset reproduced: moved slider, invoked Reset, final state Stopped with speed 0 m/s.");
        }

        private static void InitializeCnc()
        {
            var roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            var objects = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true));
            Require(objects.All(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) == 0),
                "CNC contains missing scripts.");
            Require(!Object.FindFirstObjectByType<ConveyorTwinData>() && !Object.FindFirstObjectByType<ProductSpawner>(),
                "Conveyor-specific components are active in the CNC scene.");
            machine = Object.FindFirstObjectByType<CncMachine>();
            Require(machine && Object.FindFirstObjectByType<CncDashboard>() && Object.FindFirstObjectByType<EventSystem>(),
                "Missing CNC controller, dashboard, or Event System.");
            rotor = Find<Transform>("Vertical Spindle Rotor");
            table = Find<Transform>("X Axis Workpiece Table");
            saddle = Find<Transform>("Y Axis Saddle");
            head = Find<Transform>("Z Axis Spindle Head");
            tableHome = table.localPosition;
            saddleHome = saddle.localPosition;
            headHome = head.localPosition;
            rotorHome = rotor.localRotation;
            speed = Find<Slider>("SpeedSlider");
            speed.onValueChanged.AddListener(_ => sliderEvents++);
            Require(machine.State == CncMachine.MachineState.Stopped && machine.AxisPositionMm == Vector3.zero &&
                Mathf.Approximately(speed.value, CncMachine.DefaultRpm), "CNC startup defaults.");

            if (!SessionState.GetBool("CncPhase03", false)) Capture("CNCPhase02-Machine.png", 1920, 1080, false);
            speed.value = 3200f;
            Require(Mathf.Approximately(machine.CommandRpm, 3200f), "Dynamic RPM slider callback.");
            Click("StartButton");
            Require(machine.State == CncMachine.MachineState.Running, "CNC Start.");
            Time.timeScale = 3f;
            stage = Stage.SpinUp;
        }

        private static void VerifyCnc()
        {
            switch (stage)
            {
                case Stage.SpinUp:
                    if (!Mathf.Approximately(machine.SpindleRpm, 3200f) ||
                        Mathf.Abs(machine.AxisPositionMm.x) < 10f)
                        return;
                    Require(Quaternion.Angle(rotorHome, rotor.localRotation) > 0.05f, "Spindle rotation.");
                    Require(Vector3.Angle(rotorHome * Vector3.up, rotor.localRotation * Vector3.up) < 0.05f,
                        "Spindle rotated off its local vertical axis.");
                    Click("StopButton");
                    Require(machine.State == CncMachine.MachineState.Stopped && machine.SpindleRpm == 0f, "CNC Stop.");
                    Hold(Stage.HoldStopped);
                    return;

                case Stage.HoldStopped:
                    if (!CheckHold())
                        return;
                    Click("StartButton");
                    stage = Stage.CompleteCycle;
                    return;

                case Stage.CompleteCycle:
                    if (machine.CompletedCycles < 1 || machine.AxisPositionMm.z > -71f || Mathf.Abs(machine.AxisPositionMm.x) > 25f)
                        return;
                    Require(movedX && movedY && movedZ, "All three machining axes must move.");
                    Require(Find<Text>("MachineStatus").text == "RUNNING" &&
                        Find<Text>("SpindleRPM").text.Contains("RPM") && Find<Text>("CycleCount").text == "1" &&
                        Find<Text>("AxisPositions").text.Contains("mm"), "Live dashboard telemetry.");
                    if (!SessionState.GetBool("CncPhase03", false))
                    {
                        Capture("CNCPhase02-Running.png", 1920, 1080, true);
                        Capture("CNCPhase02-Running-4x3.png", 1024, 768, true);
                    }
                    Click("EmergencyButton");
                    Require(machine.State == CncMachine.MachineState.EmergencyLatched && machine.SpindleRpm == 0f,
                        "Immediate emergency stop.");
                    Find<Button>("StartButton").onClick.Invoke();
                    Find<Button>("StopButton").onClick.Invoke();
                    machine.ReportSimulatedFault();
                    Require(machine.State == CncMachine.MachineState.EmergencyLatched, "Emergency latch.");
                    Hold(Stage.HoldEmergency);
                    return;

                case Stage.HoldEmergency:
                    if (!CheckHold())
                        return;
                    sliderEvents = 0;
                    Click("ResetButton");
                    stage = Stage.Reset;
                    return;

                case Stage.Reset:
                    Require(machine.State == CncMachine.MachineState.Stopped && machine.SpindleRpm == 0f &&
                        machine.CompletedCycles == 0 && machine.AxisPositionMm == Vector3.zero &&
                        Quaternion.Angle(rotorHome, rotor.localRotation) < 0.05f &&
                        Mathf.Approximately(machine.CommandRpm, CncMachine.DefaultRpm) &&
                        Mathf.Approximately(speed.value, CncMachine.DefaultRpm) && sliderEvents == 0,
                        "Reset restores home, clears counters and syncs RPM without a slider callback.");
                    machine.ReportSimulatedFault();
                    Require(machine.State == CncMachine.MachineState.Fault, "Simulated fault.");
                    Find<Button>("StartButton").onClick.Invoke();
                    Require(machine.State == CncMachine.MachineState.Fault, "Start must not bypass a fault.");
                    Click("ResetButton");
                    Require(machine.State == CncMachine.MachineState.Stopped, "Reset clears a simulated fault.");
                    Find<Button>("StartButton").onClick.Invoke();
                    Require(machine.State == CncMachine.MachineState.Running, "Start after Reset.");
                    stage = Stage.ResetRunning;
                    return;

                case Stage.ResetRunning:
                    if (machine.SpindleRpm <= 0f)
                        return;
                    Click("ResetButton");
                    Require(machine.State == CncMachine.MachineState.Stopped && machine.SpindleRpm == 0f &&
                        machine.AxisPositionMm == Vector3.zero, "Reset during active machining.");
                    Debug.Log("CNC_PHASE_02_CONTROLS Start, Stop, Emergency, Reset, three axes, spindle rotation, limits, completed cycle and RPM slider verified.");
                    if (SessionState.GetBool("CncPhase03", false))
                    {
                        deadline = EditorApplication.timeSinceStartup + 150d;
                        CncTelemetryVerification.Begin();
                        stage = Stage.Telemetry;
                    }
                    else
                    {
                        LeavePlayMode("done");
                    }
                    return;

                case Stage.Telemetry:
                    if (CncTelemetryVerification.Update())
                        LeavePlayMode("done");
                    return;
            }
        }

        private static void CheckTravel()
        {
            Vector3 mm = machine.AxisPositionMm;
            var min = CncMachine.MinimumTravelMm;
            var max = CncMachine.MaximumTravelMm;
            Require(mm.x >= min.x && mm.y >= min.y && mm.z >= min.z &&
                mm.x <= max.x && mm.y <= max.y && mm.z <= max.z, "Axis travel outside limits.");
            Require(Vector3.Distance(table.localPosition, tableHome + Vector3.right * mm.x * 0.01f) < 0.001f &&
                Vector3.Distance(saddle.localPosition, saddleHome + Vector3.forward * mm.y * 0.01f) < 0.001f &&
                Vector3.Distance(head.localPosition, headHome + Vector3.up * mm.z * 0.01f) < 0.001f,
                "Measured transforms disagree with axis telemetry.");
            movedX |= Mathf.Abs(mm.x) > 1f;
            movedY |= Mathf.Abs(mm.y) > 1f;
            movedZ |= Mathf.Abs(mm.z) > 1f;
        }

        private static void Hold(Stage next)
        {
            heldPosition = machine.AxisPositionMm;
            heldRotation = rotor.localRotation;
            waitUntil = EditorApplication.timeSinceStartup + 0.25d;
            stage = next;
        }

        private static bool CheckHold()
        {
            Require(machine.AxisPositionMm == heldPosition &&
                Quaternion.Angle(heldRotation, rotor.localRotation) < 0.15f, "Machine moved during a stop.");
            return EditorApplication.timeSinceStartup >= waitUntil;
        }

        internal static void Capture(string file, int width, int height, bool includeDashboard)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            Camera camera = Camera.main;
            Canvas canvas = Find<Canvas>("CNC Dashboard");
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var previousActive = RenderTexture.active;
            Vector3 originalPosition = camera.transform.position;
            Rect originalRect = camera.rect;
            float originalSize = camera.orthographicSize;
            float aspect = (float)width / height;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.targetTexture = target;
            camera.orthographicSize = Mathf.Max(CncCameraFraming.MinimumViewSize, 3.25f / (aspect * (includeDashboard ? originalRect.width : 1f)));
            if (includeDashboard)
            {
                if (originalRect.height < 0.99f)
                {
                    float viewAspect = aspect * originalRect.width / originalRect.height;
                    camera.orthographicSize = Mathf.Max(CncCameraFraming.MinimumViewSize, 3.25f / viewAspect) / originalRect.height;
                    camera.transform.position += camera.transform.up * ((1f - 2f * originalRect.center.y) * camera.orthographicSize);
                }
                camera.transform.position += camera.transform.right * ((1f - originalRect.width) * camera.orthographicSize * aspect);
                if (SessionState.GetBool("CncPhase06", false)) camera.transform.position -= camera.transform.forward * 75f;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 0.5f;
                Canvas.ForceUpdateCanvases();
            }
            else
            {
                canvas.enabled = false;
            }

            Texture2D image = null;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest
                {
                    destination = target
                });
                RenderTexture.active = target;
                image = new Texture2D(width, height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine("Screenshots", file), image.EncodeToPNG());
                Debug.Log("CNC_CAPTURE " + file);
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = null;
                camera.rect = originalRect;
                camera.orthographicSize = originalSize;
                camera.transform.position = originalPosition;
                canvas.worldCamera = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.enabled = true;
                Object.DestroyImmediate(target);
                if (image)
                    Object.DestroyImmediate(image);
            }
        }

        internal static void Click(string name)
        {
            Button button = Find<Button>(name);
            Require(button.IsInteractable(), name + " is unexpectedly disabled.");
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        internal static T Find<T>(string name) where T : Component
        {
            GameObject obj = GameObject.Find(name);
            Require(obj && obj.TryGetComponent<T>(out _), "Missing " + name);
            return obj.GetComponent<T>();
        }

        private static void RecordErrors(string message, string trace, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
                Errors.Add(message + "\n" + trace);
        }

        private static void LeavePlayMode(string next)
        {
            Application.logMessageReceived -= RecordErrors;
            EditorApplication.update -= VerifyFrame;
            Time.timeScale = 1f;
            SessionState.SetString(Key, next);
            EditorApplication.ExitPlaymode();
        }

        internal static void Require(bool valid, string message)
        {
            if (!valid)
                throw new InvalidOperationException(message);
        }

        private static void Fail(Exception exception)
        {
            SessionState.EraseString(Key);
            Application.logMessageReceived -= RecordErrors;
            EditorApplication.update -= VerifyFrame;
            Debug.LogError("CNC_PHASE_02_FAIL " + exception);
            EditorApplication.Exit(1);
        }
    }
}
