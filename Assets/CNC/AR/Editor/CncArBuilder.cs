using System;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
using Object = UnityEngine.Object;

namespace CncTwin.AR.EditorTools
{
    public static class CncArBuilder
    {
        public const string ScenePath = "Assets/Scenes/CNCDigitalTwinAR.unity";
        public const string ApkPath = "Builds/Android/CNC_AI_AR_DigitalTwin.apk";
        const string Folder = "Assets/CNC/AR/";

        [MenuItem("Tools/CNC Twin/Generate Android AR scene")]
        public static void Generate()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/CNCDigitalTwin.unity", OpenSceneMode.Single);
            var machine = Object.FindFirstObjectByType<CncMachine>();
            if (!machine || !machine.GetComponent<CncLiveInference>())
                throw new InvalidOperationException("Verified CNC desktop machine unavailable.");
            var prefab = PrefabUtility.SaveAsPrefabAsset(machine.gameObject, Folder + "CncArMachine.prefab");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var session = new GameObject("AR Session").AddComponent<ARSession>();
            session.attemptUpdate = false;
            session.enabled = false;
            var origin = new GameObject("XR Origin (AR)").AddComponent<XROrigin>();
            var camera = new GameObject("AR Camera").AddComponent<Camera>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(origin.transform, false);
            camera.transform.SetParent(offset.transform, false);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.05f,.09f,.12f);
            camera.nearClipPlane = .03f;
            camera.farClipPlane = 50f;
            camera.gameObject.tag = "MainCamera";
            camera.gameObject.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
            ConfigurePoseDriver(camera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>());
            camera.gameObject.AddComponent<ARCameraManager>().enabled = false;
            var background = camera.gameObject.AddComponent<ARCameraBackground>();
            background.enabled = false;
            origin.Camera = camera;
            origin.CameraFloorOffsetObject = offset;
            origin.CameraYOffset = 0;
            var planes = origin.gameObject.AddComponent<ARPlaneManager>();
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            var raycasts = origin.gameObject.AddComponent<ARRaycastManager>();
            var anchors = origin.gameObject.AddComponent<ARAnchorManager>();
            planes.enabled = raycasts.enabled = anchors.enabled = false;
            camera.gameObject.SetActive(false);

            var stage = new GameObject("Non-AR preview floor");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(stage.transform, false);
            floor.transform.localScale = Vector3.one * .3f;
            floor.GetComponent<MeshRenderer>().sharedMaterial = MaterialAsset("PreviewFloor", "Universal Render Pipeline/Lit", new Color(.16f,.25f,.29f));
            stage.SetActive(false);
            var preview = new GameObject("Simulation Preview Camera").AddComponent<Camera>();
            preview.transform.position = new Vector3(.75f,.55f,-.98f);
            preview.transform.LookAt(new Vector3(0,.16f,0));
            preview.fieldOfView = 48;
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = new Color(.08f,.15f,.19f);
            preview.gameObject.SetActive(false);
            var key = new GameObject("CNC light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.45f;
            key.color = new Color(.88f,.94f,1);
            key.transform.rotation = Quaternion.Euler(45,-23,0);
            RenderSettings.ambientLight = new Color(.43f,.52f,.58f);

            var marker = new GameObject("Placement reticle");
            var line = marker.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 64;
            line.startWidth = line.endWidth = .006f;
            line.sharedMaterial = MaterialAsset("PlacementRing", "Universal Render Pipeline/Unlit", new Color(.25f,1,.7f));
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2 / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle)*.14f, .003f, Mathf.Sin(angle)*.14f));
            }
            marker.SetActive(false);

            var host = new GameObject("CNC AR Experience");
            var placement = host.AddComponent<CncArPlacement>();
            var hud = host.AddComponent<CncArHud>();
            placement.Configure(session, planes, raycasts, anchors, background, camera, preview, stage, prefab, marker, hud);
            hud.Configure(placement);
            ConfigureAr();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("AR scene save failed.");
            AssetDatabase.SaveAssets();
            Debug.Log("CNC_PHASE_07_GENERATED prefab, AR scene, XR Android loader and camera background");
        }

        private static void ConfigurePoseDriver(UnityEngine.InputSystem.XR.TrackedPoseDriver driver)
        {
            var position = new UnityEngine.InputSystem.InputAction("AR position", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3");
            position.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rotation = new UnityEngine.InputSystem.InputAction("AR rotation", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion");
            rotation.AddBinding("<HandheldARInputDevice>/deviceRotation");
            driver.positionInput = new UnityEngine.InputSystem.InputActionProperty(position);
            driver.rotationInput = new UnityEngine.InputSystem.InputActionProperty(rotation);
        }

        private static Material MaterialAsset(string name, string shader, Color color)
        {
            string path = Folder + name + ".mat";
            var asset = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (asset) return asset;
            asset = new Material(Shader.Find(shader));
            asset.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void ConfigureAr()
        {
            const BuildTargetGroup android = BuildTargetGroup.Android;
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings))
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, Folder + "AndroidXRSettings.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
            }
            if (!settings.HasSettingsForBuildTarget(android)) settings.CreateDefaultSettingsForBuildTarget(android);
            if (!settings.HasManagerSettingsForBuildTarget(android)) settings.CreateDefaultManagerSettingsForBuildTarget(android);
            var manager = settings.ManagerSettingsForBuildTarget(android);
            if (!XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.ARCore.ARCoreLoader", android) &&
                !manager.activeLoaders.Any(loader => loader.GetType().Name == "ARCoreLoader"))
                throw new InvalidOperationException("ARCore loader assignment failed.");
            var core = AssetDatabase.LoadAssetAtPath<ARCoreSettings>(Folder + "ARCoreOptional.asset");
            if (!core)
            {
                core = ScriptableObject.CreateInstance<ARCoreSettings>();
                AssetDatabase.CreateAsset(core, Folder + "ARCoreOptional.asset");
            }
            core.requirement = ARCoreSettings.Requirement.Optional;
            core.depth = ARCoreSettings.Requirement.Optional;
            EditorBuildSettings.AddConfigObject("UnityEditor.XR.ARCore.ARCoreSettings", core, true);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Mobile_Renderer.asset");
            if (!renderer.rendererFeatures.Any(feature => feature is ARBackgroundRendererFeature))
            {
                var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                feature.name = "AR Camera Background";
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                var serialized = new SerializedObject(renderer);
                var map = serialized.FindProperty("m_RendererFeatureMap");
                map.arraySize = renderer.rendererFeatures.Count;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id);
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                renderer.SetDirty();
                EditorUtility.SetDirty(renderer);
            }
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "edu.cnctwin.digitaltwin.ar");
        }

        [MenuItem("Tools/CNC Twin/Build Android AR APK")]
        public static void BuildApk()
        {
            if (!File.Exists(ScenePath)) throw new InvalidOperationException("Generate the CNC AR scene first.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                throw new InvalidOperationException("Switch the active build target to Android or pass -buildTarget Android.");
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            ConfigureAr();
            AssetDatabase.SaveAssets();
            string title = PlayerSettings.productName;
            UIOrientation orientation = PlayerSettings.defaultInterfaceOrientation;
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            try
            {
                PlayerSettings.productName = "CNC AI AR Digital Twin";
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
                EditorUserBuildSettings.buildAppBundle = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath },
                    target = BuildTarget.Android, locationPathName = ApkPath, options = BuildOptions.DetailedBuildReport });
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Android build " + report.summary.result);
                bool modelPacked = report.packedAssets.SelectMany(asset => asset.contents)
                    .Any(info => info.sourceAssetPath.EndsWith("/CncTrainedModels.json", StringComparison.Ordinal));
                Debug.Log($"CNC_PHASE_07_MODEL_PACKED {modelPacked}");
                Debug.Log($"CNC_PHASE_07_APK {ApkPath} {new FileInfo(ApkPath).Length} bytes");
            }
            finally
            {
                PlayerSettings.productName = title;
                PlayerSettings.defaultInterfaceOrientation = orientation;
                EditorUserBuildSettings.buildAppBundle = bundle;
            }
        }
    }
}
