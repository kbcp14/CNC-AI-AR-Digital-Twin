using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CncTwin.EditorTools
{
    public static class CncSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/CNCDigitalTwin.unity";
        private const string MaterialPath = "Assets/CNC/CncFinish.asset";
        private static readonly Color White = new(0.90f, 0.95f, 0.98f);
        private static readonly Color Muted = new(0.62f, 0.73f, 0.80f);
        private static readonly Color Mint = new(0.34f, 0.96f, 0.71f);
        private static readonly Color Panel = new(0.052f, 0.087f, 0.118f);
        private static readonly Color Card = new(0.078f, 0.132f, 0.173f);

        [MenuItem("Tools/CNC Twin/Rebuild CNC Scene")]
        public static void Build()
        {
            if (!Application.isBatchMode &&
                !EditorUtility.DisplayDialog("Rebuild CNC scene",
                    "Replace the saved CNC scene hierarchy with the generated baseline?", "Rebuild", "Cancel"))
                return;
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
                UnityEngine.Object.DestroyImmediate(root);

            var finishes = AssetDatabase.LoadAllAssetsAtPath(MaterialPath).OfType<Material>()
                .ToDictionary(item => item.name);
            var graphite = Finish(finishes, "Graphite", new Color(0.060f, 0.090f, 0.115f), 0.2f, 0.26f);
            var enamel = Finish(finishes, "Slate enamel", new Color(0.28f, 0.39f, 0.44f), 0.12f, 0.32f);
            var shell = Finish(finishes, "Arctic enamel", new Color(0.59f, 0.69f, 0.72f), 0.15f, 0.37f);
            var steel = Finish(finishes, "Satin steel", new Color(0.48f, 0.53f, 0.55f), 0.65f, 0.42f);
            var trim = Finish(finishes, "Teal anodized", new Color(0.025f, 0.37f, 0.34f), 0.24f, 0.36f);
            var amber = Finish(finishes, "Safety orange", new Color(0.90f, 0.40f, 0.06f), 0.05f, 0.28f);
            var glass = Finish(finishes, "Tinted safety glazing", new Color(0.20f, 0.66f, 0.72f, 0.13f), 0.05f, 0.64f);
            var red = Finish(finishes, "Emergency red", new Color(0.76f, 0.035f, 0.055f), 0.04f, 0.32f);
            var floor = Finish(finishes, "Studio floor", new Color(0.10f, 0.16f, 0.20f), 0f, 0.15f);
            var lamp = Finish(finishes, "Indicator diffuser", new Color(0.31f, 0.40f, 0.37f), 0f, 0.35f);
            lamp.EnableKeyword("_EMISSION");
            lamp.SetColor("_EmissionColor", new Color(0.85f, 0.36f, 0.04f));
            lamp.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(lamp);

            Transform machine = Group("Vertical CNC Mill", null, Vector3.zero);
            Transform housing = Group("Machine Base and Enclosure", machine, Vector3.zero);
            Box("Foundation", housing, new(0f, 0.12f, 0.10f), new(4.45f, 0.24f, 3.02f), graphite);
            Box("Base Casting", housing, new(0f, 0.38f, 0.10f), new(4.26f, 0.42f, 2.84f), enamel);
            Box("Front Toe Kick", housing, new(0f, 0.33f, -1.34f), new(4.03f, 0.23f, 0.09f), shell);
            Box("Chip Tray", housing, new(0f, 0.57f, -0.06f), new(3.84f, 0.10f, 2.48f), graphite);
            Box("Back Wall", housing, new(0f, 2.20f, 1.42f), new(4.20f, 3.24f, 0.18f), shell);
            Box("Left Side Wall", housing, new(-2.06f, 2.19f, 0.12f), new(0.18f, 3.24f, 2.72f), shell);
            Box("Right Rear Side Panel", housing, new(2.06f, 2.18f, 0.68f), new(0.18f, 3.22f, 1.62f), shell);
            Box("Right Side Safety Glazing", housing, new(2.06f, 2.04f, -0.73f), new(0.025f, 2.84f, 1.18f), glass)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box("Top Cover", housing, new(0f, 3.79f, 0.09f), new(4.28f, 0.24f, 2.87f), shell);
            Box("Front Header", housing, new(0f, 3.55f, -1.31f), new(4.24f, 0.37f, 0.21f), enamel);
            Box("Header Accent", housing, new(0f, 3.40f, -1.43f), new(4.21f, 0.045f, 0.035f), trim);
            Box("Rear Service Column", housing, new(0f, 2.14f, 1.06f), new(1.22f, 2.82f, 0.47f), enamel);
            for (int index = 0; index < 6; index++)
                Box("Service Vent " + (index + 1), housing, new(2.16f, 2.63f + index * 0.085f, 0.91f),
                    new(0.028f, 0.034f, 0.76f), graphite);

            Transform door = Group("Transparent Protective Door", machine, new(0f, 1.98f, -1.32f));
            Box("Left Door Jamb", door, new(-2.00f, 0f, 0f), new(0.16f, 2.80f, 0.16f), graphite);
            Box("Right Door Jamb", door, new(2.00f, 0f, 0f), new(0.16f, 2.80f, 0.16f), graphite);
            Box("Lower Door Rail", door, new(0f, -1.34f, 0f), new(3.96f, 0.14f, 0.16f), graphite);
            Box("Upper Door Rail", door, new(0f, 1.34f, 0f), new(3.96f, 0.12f, 0.16f), graphite);
            Box("Safety Glass", door, Vector3.zero, new(3.87f, 2.56f, 0.033f), glass)
                .GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box("Door Handle", door, new(1.59f, -0.02f, -0.15f), new(0.09f, 0.52f, 0.14f), steel);
            Box("Door Track", housing, new(0f, 0.60f, -1.25f), new(3.93f, 0.065f, 0.16f), steel);

            for (int index = -1; index <= 1; index += 2)
            {
                Box("Y Guideway", machine, new(index * 0.64f, 0.66f, 0.01f), new(0.14f, 0.09f, 2.12f), steel);
                Box("Z Guideway", machine, new(index * 0.43f, 2.24f, 0.74f), new(0.14f, 2.43f, 0.12f), steel);
            }

            Transform saddle = Group("Y Axis Saddle", machine, new(0f, 0.72f, 0.0f));
            Box("Cross Saddle", saddle, Vector3.zero, new(1.53f, 0.17f, 1.24f), enamel);
            for (int index = -1; index <= 1; index += 2)
                Box("X Guideway", saddle, new(0f, 0.085f, index * 0.43f), new(2.93f, 0.07f, 0.10f), steel);

            Transform table = Group("X Axis Workpiece Table", saddle, new(0f, 0.15f, 0f));
            Box("Table Platen", table, Vector3.zero, new(2.47f, 0.14f, 1.43f), steel);
            for (int index = -2; index <= 2; index++)
                Box("T-Slot " + (index + 3), table, new(0f, 0.072f, index * 0.24f), new(2.43f, 0.008f, 0.029f), graphite);

            Transform workpiece = Group("Aluminium Workpiece", table, new(0f, 0.17f, 0f));
            Box("Stock", workpiece, Vector3.zero, new(1.30f, 0.19f, 0.79f), steel);
            for (int index = -1; index <= 1; index += 2)
            {
                Transform clamp = Group(index < 0 ? "Left Clamp" : "Right Clamp", table, new(index * 0.83f, 0.12f, 0f));
                Box("Clamp Foot", clamp, Vector3.zero, new(0.23f, 0.09f, 0.37f), graphite);
                Box("Clamp Jaw", clamp, new(-index * 0.10f, 0.075f, 0f), new(0.30f, 0.075f, 0.30f), amber);
                Cylinder("Clamp Fastener", clamp, new(index * 0.025f, 0.14f, 0f), 0.065f, 0.07f, steel);
            }

            Transform head = Group("Z Axis Spindle Head", machine, new(0f, 2.985f, 0f));
            Box("Z Carriage", head, new(0f, 0.09f, 0.56f), new(1.03f, 0.73f, 0.43f), graphite);
            Box("Spindle Housing", head, new(0f, -0.13f, 0.14f), new(0.87f, 0.74f, 0.84f), enamel);
            Box("Spindle Housing Accent", head, new(0f, -0.03f, -0.29f), new(0.65f, 0.19f, 0.048f), trim);
            Transform motor = Group("Spindle Motor", head, new(0f, 0.42f, 0f));
            Cylinder("Motor Body", motor, Vector3.zero, 0.32f, 0.44f, graphite);
            Cylinder("Motor Cap", motor, new(0f, 0.22f, 0f), 0.33f, 0.08f, steel);
            for (int index = 0; index < 5; index++)
                Cylinder("Cooling Fin " + (index + 1), motor, new(0f, -0.16f + index * 0.07f, 0f), 0.35f, 0.023f, enamel);
            Transform rotor = Group("Vertical Spindle Rotor", head, new(0f, -0.49f, 0f));
            Cylinder("Spindle Shaft", rotor, new(0f, -0.10f, 0f), 0.20f, 0.29f, steel);
            Cylinder("Tool Holder", rotor, new(0f, -0.29f, 0f), 0.13f, 0.18f, graphite);
            Box("Spindle Rotation Marker", rotor, new(0f, -0.13f, -0.20f), new(0.068f, 0.10f, 0.028f), amber);
            Transform tool = Group("Cutting Tool", rotor, new(0f, -0.39f, 0f));
            Cylinder("Tool Shank", tool, new(0f, -0.045f, 0f), 0.065f, 0.14f, steel);
            Cylinder("End Mill", tool, new(0f, -0.17f, 0f), 0.074f, 0.19f, steel);
            for (int index = 0; index < 4; index++)
            {
                var groove = Box("Flute " + (index + 1), tool, new(0f, -0.17f, -0.064f),
                    new(0.022f, 0.16f, 0.034f), graphite);
                groove.RotateAround(tool.position, tool.up, index * 90f);
            }

            Transform console = Group("Physical Control Panel", machine, new(2.14f, 2.04f, -0.77f));
            console.localRotation = Quaternion.Euler(0f, -12f, 0f);
            Box("Console Mount", console, new(-0.05f, 0f, 0.16f), new(0.34f, 0.21f, 0.53f), steel);
            Box("Pendant Housing", console, new(0.30f, 0f, 0f), new(0.66f, 0.94f, 0.22f), graphite);
            Box("Display Bezel", console, new(0.30f, 0.21f, -0.116f), new(0.55f, 0.35f, 0.035f), enamel);
            Box("Display Glass", console, new(0.30f, 0.21f, -0.139f), new(0.46f, 0.26f, 0.022f), trim);
            for (int row = 0; row < 2; row++)
                for (int column = 0; column < 4; column++)
                    Box("Pendant Key", console, new(0.128f + column * 0.112f, -0.04f - row * 0.09f, -0.126f),
                        new(0.067f, 0.048f, 0.026f), steel);
            var estop = Cylinder("Emergency Mushroom", console, new(0.44f, -0.30f, -0.145f), 0.081f, 0.09f, red);
            estop.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Transform indicator = Group("Machine Status Beacon", machine, new(1.59f, 3.91f, 0.17f));
            Cylinder("Beacon Pedestal", indicator, new(0f, 0.12f, 0f), 0.075f, 0.25f, graphite);
            Renderer statusLamp = Cylinder("Status Diffuser", indicator, new(0f, 0.29f, 0f), 0.103f, 0.17f, lamp).GetComponent<Renderer>();
            Cylinder("Beacon Cap", indicator, new(0f, 0.39f, 0f), 0.107f, 0.045f, graphite);

            machine.gameObject.AddComponent<CncMachine>().Configure(table, saddle, head, rotor, statusLamp);
            BuildStage(floor);
            var telemetry = machine.gameObject.AddComponent<CncTelemetry>();
            var inference = machine.gameObject.AddComponent<CncLiveInference>();
            var targets = new Renderer[6];
            targets[(int)CncFault.SpindleOverheating] = head.Find("Spindle Housing").GetComponent<Renderer>();
            targets[(int)CncFault.BearingDegradation] = Cylinder("Spindle Bearing Housing", head,
                new Vector3(0f, -0.48f, 0f), .23f, .12f, steel).GetComponent<Renderer>();
            targets[(int)CncFault.ExcessiveToolWear] = tool.Find("End Mill").GetComponent<Renderer>();
            targets[(int)CncFault.MotorOverload] = Box("Spindle Motor Front Cover", motor,
                new Vector3(0f, -.34f, -.51f), new Vector3(.55f, .23f, .11f), graphite).GetComponent<Renderer>();
            targets[(int)CncFault.LowCoolant] = Box("Coolant Reservoir", machine,
                new Vector3(1.68f, .55f, -.80f), new Vector3(.55f, .55f, .6f), trim).GetComponent<Renderer>();
            machine.gameObject.AddComponent<CncFaultHighlight>().Configure(inference, targets);
            BuildDashboard(machine.GetComponent<CncMachine>(), telemetry, inference);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("The CNC scene could not be saved.");
            Debug.Log("CNC_PHASE_02_GENERATED " + ScenePath);
        }

        private static Material Finish(Dictionary<string, Material> finishes, string name, Color color,
            float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader)
                throw new InvalidOperationException("URP Lit is required for the CNC scene.");

            if (!finishes.TryGetValue(name, out Material material))
            {
                material = new Material(shader) { name = name };
                if (finishes.Count == 0)
                    AssetDatabase.CreateAsset(material, MaterialPath);
                else
                    AssetDatabase.AddObjectToAsset(material, MaterialPath);
                finishes.Add(name, material);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (color.a < 1f)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetShaderPassEnabled("ShadowCaster", false);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildStage(Material floor)
        {
            Transform stage = Group("Studio", null, Vector3.zero);
            Box("Studio Platform", stage, new(0f, -0.14f, 0f), new(52f, 0.23f, 52f), floor);
            for (int index = -3; index <= 3; index++)
                Box("Floor seams", stage, new Vector3(index * 2.3f, -0.023f, 0),
                    new Vector3(0.025f, 0.009f, 23f), floor);
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.56f, 0.63f, 0.68f);
            RenderSettings.fog = false;

            var camera = Group("CNC View Camera", stage, new(5.0f, 4.35f, -10.8f)).gameObject.AddComponent<Camera>();
            camera.gameObject.tag = "MainCamera";
            camera.transform.LookAt(new Vector3(0.24f, 2.22f, 0.04f));
            camera.orthographic = true;
            camera.orthographicSize = CncCameraFraming.MinimumViewSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.10f, 0.15f, 0.20f);
            camera.rect = new Rect(0f, 0.43f, 0.50f, 0.47f);
            camera.gameObject.AddComponent<CncCameraFraming>();

            var key = Group("Key Light", stage, Vector3.zero).gameObject.AddComponent<Light>();
            key.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            key.type = LightType.Directional;
            key.color = new Color(0.83f, 0.92f, 1f);
            key.intensity = 1.55f;
            key.shadows = LightShadows.Soft;
            RenderSettings.sun = key;

            var fill = Group("Enclosure Fill", stage, new(0.15f, 3.12f, -0.97f)).gameObject.AddComponent<Light>();
            fill.transform.rotation = Quaternion.Euler(32f, 0f, 0f);
            fill.type = LightType.Spot;
            fill.color = new Color(0.70f, 0.87f, 1f);
            fill.intensity = 12f;
            fill.range = 7f;
            fill.spotAngle = 96f;
        }

        private static void BuildDashboard(CncMachine machine, CncTelemetry telemetry, CncLiveInference inference)
        {
            var canvas = new GameObject("CNC Dashboard", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var overlay = canvas.GetComponent<RectTransform>();
            var rail = Rect("Control Rail", overlay, new(0.77f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            ImageFor(rail, Panel);
            ImageFor(Rect("Rail Accent", rail, Vector2.zero, new(0f, 1f), Vector2.zero, new(5f, 0f)), Mint);
            Label("Dashboard Title", rail, font, "Machine control", 38, White, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(34f, 0f), new(-31f, 0f), 0.907f, 0.977f);
            Label("Dashboard Context", rail, font, "Live simulation telemetry", 22, Muted, FontStyle.Normal, TextAnchor.MiddleLeft,
                new(35f, 0f), new(-31f, 0f), 0.880f, 0.918f);

            var statusCard = Band("Status Card", rail, 0.766f, 0.857f);
            Label("Status Caption", statusCard, font, "MACHINE STATUS", 20, Muted, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(17f, 0f), new(-17f, 0f), 0.55f, 0.98f);
            Text status = Label("MachineStatus", statusCard, font, "STOPPED", 29, new Color(1f, 0.78f, 0.43f),
                FontStyle.Bold, TextAnchor.MiddleLeft, new(17f, 0f), new(-17f, 0f), 0.07f, 0.60f);


            var cycles = Band("Cycle Card", rail, 0.632f, 0.748f);
            Label("Cycles Caption", cycles, font, "COMPLETED CYCLES", 19, Muted, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(15f, 0f), new(-10f, 0f), 0.60f, 0.93f);
            Text count = Label("CycleCount", cycles, font, "0", 39, White, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(15f, 0f), new(-12f, 0f), 0.11f, 0.65f);

            var axesCard = Band("Axes Card", rail, 0.438f, 0.614f);
            Label("Axes Caption", axesCard, font, "AXIS POSITION", 20, Muted, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(17f, 0f), new(-17f, 0f), 0.73f, 0.97f);
            Text axes = Label("AxisPositions", axesCard, font, "X     0.0 mm\nY     0.0 mm\nZ     0.0 mm", 29, White,
                FontStyle.Normal, TextAnchor.MiddleLeft, new(17f, 0f), new(-17f, 0f), 0.04f, 0.73f);

            var speedBand = Band("Spindle Command", rail, 0.303f, 0.419f);
            Label("Speed Caption", speedBand, font, "SPINDLE SETPOINT", 20, Muted, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(17f, 0f), new(-17f, 0f), 0.57f, 0.93f);
            Text command = Label("CommandRPM", speedBand, font, "2,400 RPM", 23, Mint, FontStyle.Bold, TextAnchor.MiddleRight,
                new(17f, 0f), new(-17f, 0f), 0.57f, 0.93f);
            Slider slider = SpeedSlider(speedBand);

            Button start = Control("StartButton", "Start", rail, font, 0f, 0.5f, 0.210f, 0.281f, 34f, -7f,
                new Color(0.08f, 0.39f, 0.31f));
            Button stop = Control("StopButton", "Stop", rail, font, 0.5f, 1f, 0.210f, 0.281f, 7f, -31f,
                new Color(0.17f, 0.25f, 0.31f));
            Button emergency = Control("EmergencyButton", "Emergency stop", rail, font, 0f, 0.64f, 0.120f, 0.190f, 34f, -7f,
                new Color(0.69f, 0.13f, 0.17f));
            Button reset = Control("ResetButton", "Reset", rail, font, 0.64f, 1f, 0.120f, 0.190f, 7f, -31f,
                new Color(0.17f, 0.25f, 0.31f));
            Label("Simulation Notice", rail, font, "Simulation only. No industrial validation.", 19, Muted,
                FontStyle.Normal, TextAnchor.MiddleLeft, new(34f, 0f), new(-29f, 0f), 0.037f, 0.095f);

            BuildOperations(overlay, canvas, font, telemetry, inference);
            BuildTelemetry(overlay, canvas, font, telemetry);
            canvas.AddComponent<CncDashboard>().Configure(machine, status, command, count, axes,
                start, stop, emergency, reset, slider);
            new GameObject("CNC Event System", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private static void BuildOperations(RectTransform overlay, GameObject canvas, Font font, CncTelemetry telemetry, CncLiveInference inference)
        {
            var left = Rect("Operations", overlay, Vector2.zero, new(0.5f, 1f), Vector2.zero, Vector2.zero);
            var header = Band("Project header", left, 0.9f, 1f, left: 0, right: 0);
            Label("Machine Title", header, font, "AI-Driven AR Digital Twin", 33, White, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(24, 0), new(-16, 0), 0.48f, 0.94f);
            Label("Project Scope", header, font, "Predictive Maintenance and Fault Diagnosis of CNC Milling Machines",
                19, Muted, FontStyle.Normal, TextAnchor.MiddleLeft, new(24, 0), new(-16, 0), 0.24f, 0.56f);
            Label("Machine ID", header, font, "CNC-01  /  VERTICAL MILL  /  SIMULATED DATA", 16, Mint, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(24, 0), new(-16, 0), 0.02f, 0.28f);

            var viewBar = Band("Viewport controls", left, 0.43f, 0.472f, left: 0, right: 0);
            Label("Camera Help", viewBar, font, "Right drag to orbit  ·  Scroll to zoom", 17, Muted, FontStyle.Normal,
                TextAnchor.MiddleLeft, new(18, 0), new(-160, 0));
            Button reset = Control("ResetCameraButton", "Reset view", viewBar, font, 0.72f, 1f, 0.08f, 0.92f,
                0, -12, new Color(0.17f, 0.25f, 0.31f));

            ImageFor(Rect("Operations Background", left, Vector2.zero, new(1, 0.43f), Vector2.zero, Vector2.zero), Panel);
            var chart = Band("Sensor trend", left, 0.216f, 0.423f, left: 12, right: -12);
            Text title = Label("TrendTitle", chart, font, "Temperature · °C", 22, White, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(12, 0), new(-200, 0), 0.77f, 1f);
            Button back = Control("PreviousTrendButton", "‹", chart, font, 0.83f, 0.91f, 0.79f, 0.98f,
                2, -2, new Color(0.17f, 0.25f, 0.31f));
            Button next = Control("NextTrendButton", "›", chart, font, 0.91f, 1f, 0.79f, 0.98f,
                2, -8, new Color(0.17f, 0.25f, 0.31f));
            Label("TrendLegend", chart, font, "60 s  ·  Amber warning  ·  Red critical", 16, Muted, FontStyle.Normal,
                TextAnchor.MiddleRight, new(250, 0), new(-180, 0), 0.77f, 1f);
            Text scale = Label("TrendScale", chart, font, "150", 16, Muted, FontStyle.Normal, TextAnchor.MiddleLeft,
                new(9, 0), new(-8, 0), 0.68f, 0.83f);
            Label("TrendZero", chart, font, "0", 16, Muted, FontStyle.Normal, TextAnchor.MiddleLeft,
                new(9, 0), new(-8, 0), 0.10f, 0.25f);
            var plot = Rect("TrendPlot", chart, new(0, 0.18f), new(1, 0.76f), new(54, 0), new(-19, 0))
                .gameObject.AddComponent<CncTrendGraph>();
            plot.raycastTarget = false;
            for (int i = 0; i < 5; i++)
            {
                float fraction = i / 4f;
                var tick = Rect("Time tick", chart, new(fraction, 0), new(fraction, 0.18f),
                    new(Mathf.Lerp(54, -19, fraction) - 36, 0), new(Mathf.Lerp(54, -19, fraction) + 28, 0));
                Label("Seconds", tick, font, i == 4 ? "Now" : $"{i * 15 - 60} s", 16, Muted,
                    FontStyle.Normal, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.zero);
            }

            var history = Band("Event history", left, 0.014f, 0.207f, 0, 0.51f, 12, -4);
            Label("History Title", history, font, "RECENT EVENTS · ELAPSED TIME", 18, Mint, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(12, 0), new(-8, 0), 0.78f, 0.99f);
            Text events = Label("EventHistory", history, font, "", 18, White, FontStyle.Normal, TextAnchor.UpperLeft,
                new(12, 0), new(-8, 0), 0.06f, 0.76f);
            var ai = Band("AI integration", left, 0.014f, 0.207f, 0.51f, 1, 4, -12);
            Label("AI Title", ai, font, "TRAINED AI · SYNTHETIC ESTIMATES", 18, Mint, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(12, 0), new(-8, 0), 0.78f, 0.99f);
            Text diagnosis = Label("AI Diagnosis", ai, font, "Warming up", 19, White, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(12, 0), new(-8, 0), 0.59f, 0.80f);
            Text future = Label("AI Forecast", ai, font, "", 16, Muted, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(12, 0), new(-8, 0), 0.42f, 0.60f);
            Text detail = Label("AI Details", ai, font, "", 16, Muted, FontStyle.Normal,
                TextAnchor.UpperLeft, new(12, 0), new(-8, 0), 0.01f, 0.42f);
            canvas.AddComponent<CncAiPanel>().Configure(inference, diagnosis, future, detail);

            var controls = (RectTransform)overlay.Find("Control Rail");
            Text duration = Label("OperatingDuration", controls, font, "00:00:00", 22, Mint, FontStyle.Bold,
                TextAnchor.MiddleRight, new(34, 0), new(-31, 0), 0.852f, 0.883f);
            Label("Operating Header", controls, font, "RUN TIME", 17, Muted, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(34, 0), new(-31, 0), 0.852f, 0.883f);
            canvas.AddComponent<CncOperationsMonitor>().Configure(telemetry, plot, title, scale,
                duration, events, back, next, reset, UnityEngine.Object.FindFirstObjectByType<CncCameraFraming>());
        }

        private static void BuildTelemetry(RectTransform overlay, GameObject canvas, Font font, CncTelemetry telemetry)
        {
            var rail = Rect("Telemetry Rail", overlay, new(0.50f, 0f), new(0.77f, 1f), Vector2.zero, Vector2.zero);
            ImageFor(rail, new Color(0.038f, 0.064f, 0.092f));
            ImageFor(Rect("Panel Accent", rail, Vector2.zero, new(0f, 1f), Vector2.zero, new(4f, 0f)), Mint);
            Label("Telemetry Title", rail, font, "Simulated sensors", 34, White, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(23f, 0f), new(-18f, 0f), 0.918f, 0.977f);

            var summary = Band("Rule Thresholds", rail, 0.858f, 0.909f, left: 23f, right: -15f);
            Label("Threshold Caption", summary, font, "READING THRESHOLDS", 16, Muted, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(10f, 0f), new(-9f, 0f));
            Text overall = Label("SensorOverall", summary, font, "NORMAL", 19, Mint, FontStyle.Bold,
                TextAnchor.MiddleRight, new(155f, 0f), new(-9f, 0f));

            string[] names = { "Spindle temperature", "Vibration RMS", "Spindle speed", "Motor current", "Tool wear", "Cutting force", "Coolant level" };
            string[] defaults = { "24.0 °C", "0.06 mm/s", "0 RPM", "0.0 A", "2.0 %", "0 N", "95.0 %" };
            var readings = new Text[names.Length];
            var levels = new System.Collections.Generic.List<Text>();
            for (int index = 0; index < names.Length; index++)
            {
                float top = 0.844f - index * 0.060f;
                var row = Band(names[index], rail, top - 0.051f, top, left: 23f, right: -15f);
                var caption = Rect("Sensor Name", row, Vector2.zero, new(0.46f, 1f), Vector2.zero, Vector2.zero);
                Label("Name", caption, font, names[index], 19, Muted, FontStyle.Normal,
                    TextAnchor.MiddleLeft, new(10f, 0f), new(-2f, 0f));
                var numeric = Rect("Measurement", row, new(0.46f, 0f), new(0.75f, 1f), Vector2.zero, Vector2.zero);
                readings[index] = Label(index == 2 ? "SpindleRPM" : $"SensorValue{index}", numeric, font, defaults[index],
                    21, White, FontStyle.Bold, TextAnchor.MiddleRight, Vector2.zero, new(-4f, 0f));
                var indicator = Rect("Threshold", row, new(0.75f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
                Text level = Label("Threshold Level", indicator, font, index == 2 ? "LIVE" : "NORMAL", 16, Mint,
                    FontStyle.Bold, TextAnchor.MiddleRight, new(2f, 0f), new(-9f, 0f));
                if (index != 2)
                    levels.Add(level);
            }

            Label("Fault Title", rail, font, "Fault injection", 31, White, FontStyle.Bold, TextAnchor.MiddleLeft,
                new(23f, 0f), new(-15f, 0f), 0.371f, 0.428f);
            var truth = Band("Ground Truth Card", rail, 0.258f, 0.371f, left: 23f, right: -15f);
            Label("Ground Truth Caption", truth, font, "INJECTED GROUND TRUTH", 16, Muted, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(10f, 0f), new(-10f, 0f), 0.58f, 0.95f);
            Text fault = Label("ActiveFault", truth, font, "Normal operation", 24, White, FontStyle.Bold,
                TextAnchor.MiddleLeft, new(10f, 0f), new(-10f, 0f), 0.14f, 0.65f);

            var dropdown = DefaultControls.CreateDropdown(new DefaultControls.Resources());
            dropdown.name = "FaultScenario";
            var rect = dropdown.GetComponent<RectTransform>();
            rect.SetParent(rail, false);
            rect.anchorMin = new Vector2(0f, 0.201f);
            rect.anchorMax = new Vector2(1f, 0.246f);
            rect.offsetMin = new Vector2(23f, 0f);
            rect.offsetMax = new Vector2(-15f, 0f);
            var scenario = dropdown.GetComponent<Dropdown>();
            scenario.options.Clear();
            scenario.AddOptions(new System.Collections.Generic.List<string>(CncTelemetryPanel.FaultNames));
            dropdown.GetComponent<Image>().color = new Color(0.14f, 0.22f, 0.26f);
            scenario.captionText.color = White;
            var arrow = dropdown.transform.Find("Arrow").GetComponent<Image>();
            arrow.enabled = false;
            Label("Chevron", arrow.rectTransform, font, "▼", 18, Mint, FontStyle.Bold,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            scenario.template.GetComponent<Image>().color = Panel;
            scenario.captionText.fontSize = 22;
            scenario.captionText.resizeTextForBestFit = true;
            scenario.captionText.resizeTextMinSize = 13;
            scenario.captionText.resizeTextMaxSize = 22;
            scenario.itemText.fontSize = 19;
            scenario.itemText.color = White;
            var itemToggle = scenario.itemText.transform.parent.GetComponent<Toggle>();
            ((Image)itemToggle.targetGraphic).color = new Color(0.14f, 0.22f, 0.26f);
            ((Image)itemToggle.graphic).color = Mint;
            var itemLayout = scenario.itemText.transform.parent.GetComponent<RectTransform>();
            itemLayout.sizeDelta = new Vector2(itemLayout.sizeDelta.x, 28f);
            scenario.template.sizeDelta = new Vector2(scenario.template.sizeDelta.x, 172f);
            scenario.SetValueWithoutNotify(0);
            scenario.RefreshShownValue();

            var severityCard = Band("Fault Severity", rail, 0.114f, 0.19f, left: 23f, right: -15f);
            Text severity = Label("FaultSeverity", severityCard, font, "Set severity  75%", 19, White, FontStyle.Normal,
                TextAnchor.MiddleLeft, new(10f, 0f), new(-10f, 0f), 0.51f, 0.96f);
            Slider slider = SpeedSlider(severityCard, "FaultSeveritySlider", 0f, 1f, 0.75f, false);
            Button inject = Control("InjectFaultButton", "Inject", rail, font, 0f, 0.5f, 0.044f, 0.101f, 23f, -5f,
                new Color(0.15f, 0.36f, 0.32f));
            Button clear = Control("ClearFaultButton", "Clear", rail, font, 0.5f, 1f, 0.044f, 0.101f, 5f, -15f,
                new Color(0.17f, 0.25f, 0.31f));

            canvas.AddComponent<CncTelemetryPanel>().Configure(telemetry, readings, levels.ToArray(), overall, fault,
                severity, scenario, slider, inject, clear);
        }

        private static Slider SpeedSlider(RectTransform parent, string name = "SpeedSlider",
            float minimum = CncMachine.MinimumRpm, float maximum = CncMachine.MaximumRpm,
            float initial = CncMachine.DefaultRpm, bool wholeNumbers = true)
        {
            var root = Rect(name, parent, new(0f, 0.06f), new(1f, 0.56f), new(20f, 0f), new(-20f, 0f));
            ImageFor(root, Color.clear).raycastTarget = true;
            ImageFor(Rect("Track", root, new(0f, 0.5f), new(1f, 0.5f), new(0f, -5f), new(0f, 5f)),
                new Color(0.19f, 0.32f, 0.38f));

            var handleArea = Rect("Handle Travel", root, new(0f, 0.5f), new(1f, 0.5f), new(12f, -14f), new(-12f, 14f));
            var handle = Rect("Grip", handleArea, Vector2.zero, Vector2.up, new(-12f, 0f), new(12f, 0f));
            Image grip = ImageFor(handle, Mint);
            grip.raycastTarget = true;
            var slider = root.gameObject.AddComponent<Slider>();
            slider.handleRect = handle;
            slider.targetGraphic = grip;
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.wholeNumbers = wholeNumbers;
            slider.SetValueWithoutNotify(initial);
            return slider;
        }

        private static Button Control(string name, string caption, RectTransform parent, Font font,
            float x0, float x1, float y0, float y1, float left, float right, Color tint)
        {
            var rect = Rect(name, parent, new(x0, y0), new(x1, y1), new(left, 0f), new(right, 0f));
            Image image = ImageFor(rect, tint);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.disabledColor = new Color(0.59f, 0.62f, 0.65f, 0.65f);
            colors.highlightedColor = new Color(0.88f, 0.95f, 1f);
            colors.pressedColor = new Color(0.68f, 0.77f, 0.84f);
            button.colors = colors;
            Label("Caption", rect, font, caption, 26, White, FontStyle.Bold, TextAnchor.MiddleCenter,
                new(8f, 0f), new(-8f, 0f));
            return button;
        }

        private static RectTransform Band(string name, RectTransform parent, float y0, float y1,
            float x0 = 0f, float x1 = 1f, float left = 34f, float right = -31f)
        {
            var rect = Rect(name, parent, new(x0, y0), new(x1, y1), new(left, 0f), new(right, 0f));
            ImageFor(rect, Card);
            return rect;
        }

        private static Text Label(string name, RectTransform parent, Font font, string content, int size, Color color,
            FontStyle style, TextAnchor align, Vector2 min, Vector2 max, float y0 = 0f, float y1 = 1f)
        {
            var rect = Rect(name, parent, new(0f, y0), new(1f, y1), min, max);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = align;
            text.text = content;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private static Image ImageFor(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Transform Group(string name, Transform parent, Vector3 position)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            transform.localPosition = position;
            return transform;
        }

        private static Transform Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            return Primitive(PrimitiveType.Cube, name, parent, position, scale, material);
        }

        private static Transform Cylinder(string name, Transform parent, Vector3 position, float radius, float height,
            Material material)
        {
            return Primitive(PrimitiveType.Cylinder, name, parent, position,
                new Vector3(radius * 2f, height * 0.5f, radius * 2f), material);
        }

        private static Transform Primitive(PrimitiveType type, string name, Transform parent, Vector3 position,
            Vector3 scale, Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
            return obj.transform;
        }
    }
}
