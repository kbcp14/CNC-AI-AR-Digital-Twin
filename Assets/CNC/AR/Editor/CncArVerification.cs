using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using static CncTwin.EditorTools.CncPlayModeVerification;

namespace CncTwin.AR.EditorTools
{
    [InitializeOnLoad]
    public static class CncArVerification
    {
        private const string Key = "CncPhase07";
        private static double timeout;
        private static int stage;
        private static CncMachine machine;
        private static CncArPlacement placement;
        private static CncArHud hud;
        [Serializable] private class Fixture { public string name; public double[] samples; }
        [Serializable] private class Fixtures { public Fixture[] cases; }

        static CncArVerification() => EditorApplication.playModeStateChanged += Changed;

        public static void Run()
        {
            CncTwin.EditorTools.CncAiVerification.VerifyParity();
            CncArBuilder.Generate();
            EditorSceneManager.OpenScene("Assets/Scenes/CNCDigitalTwin.unity", OpenSceneMode.Single);
            SessionState.SetString(Key, "Desktop");
            EditorApplication.EnterPlaymode();
        }

        private static void Changed(PlayModeStateChange state)
        {
            string phase = SessionState.GetString(Key, "");
            if (phase.Length == 0) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                timeout = EditorApplication.timeSinceStartup + 60;
                EditorApplication.update += Step;
                Application.logMessageReceived += RuntimeError;
            }
            if (state == PlayModeStateChange.EnteredEditMode && phase == "AR")
            {
                EditorSceneManager.OpenScene(CncArBuilder.ScenePath, OpenSceneMode.Single);
                EditorApplication.EnterPlaymode();
            }
            else if (state == PlayModeStateChange.EnteredEditMode && phase == "Done")
            {
                SessionState.EraseString(Key);
                Debug.Log("CNC_PHASE_07_PASS Desktop and editor preview checks executed.");
                EditorApplication.delayCall += Finish;
            }
        }

        private static void Finish()
        {
            try
            {
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cncBuildAfterPreview") >= 0)
                    CncArBuilder.BuildApk();
                EditorApplication.Exit(0);
            }
            catch (Exception error) { Fail(error); }
        }

        private static void RuntimeError(string message, string stack, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
                Fail(new InvalidOperationException(message + "\n" + stack));
        }

        private static void Step()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < timeout, "Phase 7 verification timed out.");
                if (Time.frameCount < 4) return;
                if (SessionState.GetString(Key, "") == "Desktop") CheckDesktop();
                else CheckPreview();
            }
            catch (Exception error) { Fail(error); }
        }

        private static void CheckDesktop()
        {
            if (stage == 0)
            {
                machine = UnityEngine.Object.FindFirstObjectByType<CncMachine>();
                Require(machine, "Desktop machine missing.");
                Click("StartButton");
                Time.timeScale = 5;
                stage = 1;
                return;
            }
            if (machine.CompletedCycles == 0) return;
            Require(machine.GetComponent<CncLiveInference>().Availability == "Available", "Desktop live model.");
            Click("EmergencyButton");
            machine.StartMachine();
            Require(machine.State == CncMachine.MachineState.EmergencyLatched, "Desktop emergency latch.");
            Click("ResetButton");
            Require(machine.State == CncMachine.MachineState.Stopped && machine.CompletedCycles == 0 &&
                machine.GetComponent<CncLiveInference>().History == 0, "Desktop Reset.");
            Debug.Log("CNC_PHASE_07_DESKTOP Motion, live AI, emergency and Reset verified.");
            Leave("AR");
        }

        private static void CheckPreview()
        {
            if (stage == 0)
            {
                placement = UnityEngine.Object.FindFirstObjectByType<CncArPlacement>();
                hud = UnityEngine.Object.FindFirstObjectByType<CncArHud>();
                Require(hud && placement && placement.Preview && UnityEngine.Object.FindFirstObjectByType<ARSession>(FindObjectsInactive.Include),
                    "AR scene or explicit simulation preview missing.");
                Require(!placement.Machine, "Machine instantiated before placement.");
                Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .All(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0),
                    "Missing AR scene script.");
                Capture(placement.View, "CNCPhase07-Preview-Reticle.png");
                placement.Place(new Pose(Vector3.zero, Quaternion.identity));
                machine = placement.Machine;
                Require(machine && Mathf.Approximately(machine.transform.localScale.x, .10f), "Default tabletop scale.");
                placement.Place(new Pose(Vector3.one, Quaternion.identity));
                Require(UnityEngine.Object.FindObjectsByType<CncMachine>(FindObjectsSortMode.None).Length == 1 &&
                    placement.Machine == machine, "Duplicate placement.");
                placement.TransformMachine(100, 40);
                Require(Mathf.Approximately(machine.transform.localScale.x, .28f) &&
                    Mathf.Abs(Mathf.DeltaAngle(40, machine.transform.localEulerAngles.y)) < .01f, "Scale clamp and yaw.");
                placement.TransformMachine(.1f / .28f, -40);
                placement.RequestReposition();
                placement.Place(new Pose(new Vector3(.12f,0,0), Quaternion.identity));
                Require(placement.Machine == machine && Vector3.Distance(machine.transform.position, new Vector3(.12f,0,0)) < .001f,
                    "Reposition should preserve the instance.");
                Require(machine.GetComponentsInChildren<Transform>(true).All(t =>
                    GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0), "Missing prefab script.");
                placement.RequestReposition();
                placement.Place(new Pose(Vector3.zero, Quaternion.identity));
                machine.SetCommandRpm(3400);
                hud.Operate(CncArHud.MachineAction.Start);
                Time.timeScale = 8;
                stage = 1;
                return;
            }

            var ai = machine.GetComponent<CncLiveInference>();
            var telemetry = machine.GetComponent<CncTelemetry>();
            if (stage == 1)
            {
                if (machine.CompletedCycles < 1 || ai.Availability != "Available") return;
                Require(telemetry.Reading.Rpm > 3000 && telemetry.Reading.Temperature > 25,
                    "Placed model telemetry did not advance.");
                Capture(placement.View, "CNCPhase07-Preview-Normal.png");
                telemetry.Inject(CncFault.BearingDegradation, 1);
                stage = 2;
                return;
            }
            if (stage == 2)
            {
                if (telemetry.AppliedSeverity < .9f ||
                    machine.GetComponent<CncFaultHighlight>().Highlighted != CncFault.BearingDegradation) return;
                Require(CncMaintenanceGuidance.For(ai.Prediction).component.Contains("bearing"), "Maintenance guidance.");
                Capture(placement.View, "CNCPhase07-Preview-Bearing.png");
                hud.Operate(CncArHud.MachineAction.Emergency);
                hud.Operate(CncArHud.MachineAction.Start);
                Require(machine.State == CncMachine.MachineState.EmergencyLatched, "Placed machine emergency latch.");
                hud.Operate(CncArHud.MachineAction.Reset);
                Require(telemetry.Fault == CncFault.Normal && ai.History == 0 &&
                    machine.CompletedCycles == 0, "Placed machine reset.");
                var fixtures = JsonUtility.FromJson<Fixtures>(AssetDatabase
                    .LoadAssetAtPath<TextAsset>("Assets/CNC/Editor/CncHeldOutParity.json").text);
                var warning = fixtures.cases.Single(item => item.name == "EarlyWarning");
                for (int i = 0; i < 11; i++) ai.Feed(warning.samples, i * 8, -1);
                Require(ai.WarningActive && ai.EarlyWarning.HasValue, "Placed prefab early warning.");
                hud.Operate(CncArHud.MachineAction.Reset);
                placement.RemoveMachine();
                Require(!placement.Machine && !machine.gameObject.activeSelf, "Placement removal.");
                placement.Place(new Pose(Vector3.zero, Quaternion.identity));
                Require(placement.Machine && placement.Machine != machine &&
                    UnityEngine.Object.FindObjectsByType<CncMachine>(FindObjectsSortMode.None).Length == 1,
                    "Replacement lifecycle.");
                Debug.Log("CNC_PHASE_07_PREVIEW Placement, scale, rotation, replacement, live bearing inference, highlight, guidance, early warning, HUD actions, latch and reset verified.");
                Leave("Done");
            }
        }

        private static void Capture(Camera camera, string file)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var target = new RenderTexture(900, 1200, 24);
            var previous = RenderTexture.active;
            var texture = new Texture2D(900, 1200, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 900, 1200), 0, 0);
                File.WriteAllBytes(Path.Combine("Screenshots", file), texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                UnityEngine.Object.Destroy(target);
                UnityEngine.Object.Destroy(texture);
            }
        }

        private static void Leave(string next)
        {
            Application.logMessageReceived -= RuntimeError;
            EditorApplication.update -= Step;
            Time.timeScale = 1;
            SessionState.SetString(Key, next);
            EditorApplication.ExitPlaymode();
        }

        private static void Fail(Exception error)
        {
            Application.logMessageReceived -= RuntimeError;
            EditorApplication.update -= Step;
            SessionState.EraseString(Key);
            Debug.LogError("CNC_PHASE_07_FAIL " + error);
            EditorApplication.Exit(1);
        }
    }
}
