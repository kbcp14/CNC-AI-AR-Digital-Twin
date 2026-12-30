using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace CncTwin.AR
{
    public sealed class CncArPlacement : MonoBehaviour
    {
        [SerializeField] private ARSession session;
        [SerializeField] private ARPlaneManager planes;
        [SerializeField] private ARRaycastManager rays;
        [SerializeField] private ARAnchorManager anchors;
        [SerializeField] private ARCameraBackground background;
        [SerializeField] private Camera arCamera, previewCamera;
        [SerializeField] private GameObject previewStage, prefab, reticle;
        [SerializeField] private CncArHud hud;

        private readonly List<ARRaycastHit> hits = new();
        private ARCameraManager cameraManager;
        private Transform location;
        private CncArLabels labels;
        private bool pending, reposition, gesture, beganOnHud;
        private string startupMessage;
        private int generation;
        private ushort gestureFrames;
        private Coroutine startup;
        private bool cameraMonitoring, cameraStalled;
        private float lastCameraTime, lastFrameTime;
        private float scale = .10f;
        private float yaw;
        public bool Preview { get; private set; }
        public CncMachine Machine { get; private set; }
        public Camera View => Preview ? previewCamera : arCamera;
        public string State => Preview ? "Simulation preview · fixed camera" :
            ARSession.state.ToString();
        public string StartupMessage => startupMessage;
        public bool CameraStalled => !Preview && cameraStalled;
        public string CameraStatus => Preview ? State : CameraStalled
            ? "No camera background · retry AR" : cameraMonitoring && background.backgroundRenderingEnabled
                ? "Camera background active · " + ARSession.state : State + " · waiting for camera";
        public bool ShowLabels { get; set; } = true;
        public bool Gesturing => gesture;
        public bool Placing => reposition || !Machine;
        public bool HideEnclosure { get; set; }

        public void Configure(ARSession arSession, ARPlaneManager planeManager, ARRaycastManager rayManager,
            ARAnchorManager anchorManager, ARCameraBackground cameraBackground, Camera camera, Camera preview,
            GameObject stage, GameObject machine, GameObject marker, CncArHud controls)
        {
            session = arSession; planes = planeManager; rays = rayManager; anchors = anchorManager;
            background = cameraBackground; arCamera = camera; previewCamera = preview;
            previewStage = stage; prefab = machine; reticle = marker; hud = controls;
        }

        private void Awake()
        {
            cameraManager = arCamera.GetComponent<ARCameraManager>();
            cameraManager.frameReceived += OnCameraFrame;
        }

        private void OnDestroy()
        {
            if (cameraManager) cameraManager.frameReceived -= OnCameraFrame;
        }

        private void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            lastFrameTime = Time.realtimeSinceStartup;
        }

        private void Start()
        {
#if UNITY_EDITOR
            EnterPreview();
#else
            BeginAr();
#endif
        }

        public void BeginAr()
        {
            if (startup != null) StopCoroutine(startup);
            RemoveMachine();
            Preview = false;
            startupMessage = null;
            cameraMonitoring = cameraStalled = false;
            previewStage.SetActive(false);
            previewCamera.gameObject.SetActive(false);
            SetArEnabled(false);
            arCamera.gameObject.SetActive(true);
            startup = StartCoroutine(Initialize());
        }

        private IEnumerator Initialize()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                bool answered = false;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => answered = true;
                callbacks.PermissionDenied += _ => answered = true;
                Permission.RequestUserPermission(Permission.Camera, callbacks);
                yield return new WaitUntil(() => answered);
                if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                {
                    FallBackToPreview("Camera permission is required for AR. Enable it in app settings to retry.");
                    yield break;
                }
            }
#endif
            if (ARSession.state is ARSessionState.None or ARSessionState.CheckingAvailability)
                yield return ARSession.CheckAvailability();
            if (ARSession.state == ARSessionState.NeedsInstall) yield return ARSession.Install();
            if (ARSession.state is not (ARSessionState.Ready or ARSessionState.SessionInitializing or ARSessionState.SessionTracking))
            {
                FallBackToPreview("AR is unavailable. Check device support and Google Play Services for AR.");
                yield break;
            }
            cameraManager.requestedFacingDirection = CameraFacingDirection.World;
            cameraManager.autoFocusRequested = true;
            SetArEnabled(true);
            lastCameraTime = lastFrameTime = Time.realtimeSinceStartup;
            cameraMonitoring = true;
            startup = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused || Preview || !cameraMonitoring) return;
            // Reattach the background after Android resumes the camera surface.
            background.enabled = false;
            cameraManager.enabled = false;
            cameraManager.enabled = true;
            background.enabled = true;
            lastCameraTime = lastFrameTime = Time.realtimeSinceStartup;
            cameraStalled = false;
        }

        private void FallBackToPreview(string message)
        {
            startup = null;
            EnterPreview();
            startupMessage = message;
        }

        public void EnterPreview()
        {
            if (startup != null) { StopCoroutine(startup); startup = null; }
            RemoveMachine();
            Preview = true;
            startupMessage = null;
            cameraMonitoring = cameraStalled = false;
            SetArEnabled(false);
            arCamera.gameObject.SetActive(false);
            previewStage.SetActive(true);
            previewCamera.gameObject.SetActive(true);
        }

        private void SetArEnabled(bool active)
        {
            session.enabled = active;
            cameraManager.enabled = active;
            planes.enabled = active;
            rays.enabled = active;
            anchors.enabled = active;
            background.enabled = active;
        }

        private void Update()
        {
            if (cameraMonitoring && !Preview)
            {
                if (background.backgroundRenderingEnabled)
                {
                    lastCameraTime = Time.realtimeSinceStartup;
                }
                bool stalled = Time.realtimeSinceStartup - lastCameraTime > 15f ||
                    Time.realtimeSinceStartup - lastFrameTime > 15f;
                if (!stalled) cameraStalled = false;
                else if (!cameraStalled)
                {
                    cameraStalled = true;
                    Debug.LogWarning($"CNC AR camera background unavailable. Session: {ARSession.state}, " +
                        $"camera permission: {cameraManager.permissionGranted}, graphics: {SystemInfo.graphicsDeviceType}");
                }
            }
            bool live = Preview || ARSession.state == ARSessionState.SessionTracking;
            var center = new Vector2(Screen.width * .5f, Screen.height * .56f);
            Pose candidate = default;
            bool marker = live && Placing && !pending && TrySurface(center, out candidate);
            reticle.SetActive(marker);
            if (marker) reticle.transform.SetPositionAndRotation(candidate.position, candidate.rotation);
            if (labels) labels.Render(View, ShowLabels, HideEnclosure);
            if (!live) return;

            if (Input.touchCount >= 2)
            {
                gesture = true;
                if (Input.touchCount != 2) return;
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                if (hud.Blocks(a.position) || hud.Blocks(b.position) || !Machine) return;
                if (a.phase == TouchPhase.Began || b.phase == TouchPhase.Began) return;
                Vector2 now = b.position - a.position;
                Vector2 previous = (b.position - b.deltaPosition) - (a.position - a.deltaPosition);
                if (previous.magnitude > 8 && now.magnitude > 8)
                    TransformMachine(now.magnitude / previous.magnitude, Vector2.SignedAngle(previous, now));
                return;
            }
            if (Input.touchCount == 0) { gesture = false; gestureFrames = 0; }
            if (Input.touchCount == 1)
            {
                var touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began)
                {
                    gestureFrames = 0;
                    beganOnHud = hud.Blocks(touch.position);
                }
                else if (touch.phase == TouchPhase.Moved && touch.deltaPosition.sqrMagnitude > 16) gestureFrames++;
                if (!gesture && !beganOnHud && gestureFrames == 0 && touch.phase == TouchPhase.Ended &&
                    !hud.Blocks(touch.position)) Tap(touch.position);
            }
#if UNITY_EDITOR
            if (Input.GetMouseButtonUp(0) && !hud.Blocks(Input.mousePosition)) Tap(Input.mousePosition);
#endif
        }

        private void Tap(Vector2 position)
        {
            if (Placing && !pending && TrySurface(position, out Pose pose)) Place(pose);
        }

        private bool TrySurface(Vector2 position, out Pose pose)
        {
            pose = default;
            if (Preview)
            {
                var ray = previewCamera.ScreenPointToRay(position);
                if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float distance)) return false;
                pose = new Pose(ray.GetPoint(distance), Quaternion.identity);
                return true;
            }
            if (!rays.Raycast(position, hits, TrackableType.PlaneWithinPolygon)) return false;
            pose = new Pose(hits[0].pose.position, Quaternion.identity);
            return true;
        }

        public async void Place(Pose pose)
        {
            if (pending || !Placing || (!Preview && ARSession.state != ARSessionState.SessionTracking)) return;
            pending = true;
            int request = generation;
            Transform root = null;
            try
            {
                if (Preview)
                {
                    root = new GameObject("Preview placement").transform;
                    root.SetPositionAndRotation(pose.position, pose.rotation);
                }
                else
                {
                    var result = await anchors.TryAddAnchorAsync(pose);
                    if (!result.status.IsSuccess() || !result.value) return;
                    root = result.value.transform;
                }

                if (request != generation || !this) { Destroy(root.gameObject); return; }
                Transform old = location;
                location = root;
                if (!Machine)
                {
                    Machine = Instantiate(prefab, location).GetComponent<CncMachine>();
                    labels = Machine.gameObject.AddComponent<CncArLabels>();
                }
                else Machine.transform.SetParent(location, false);
                Machine.transform.localPosition = Vector3.zero;
                ApplyTransform();
                if (old) Destroy(old.gameObject);
                reposition = false;
            }
            catch (System.Exception error)
            {
                if (root && root != location) Destroy(root.gameObject);
                Debug.LogWarning("CNC placement could not complete: " + error.Message);
            }
            finally { if (request == generation) pending = false; }
        }

        public void RequestReposition() { if (Machine) reposition = true; }

        public void TransformMachine(float multiplier, float degrees)
        {
            if (!Machine || float.IsNaN(multiplier) || float.IsInfinity(multiplier) ||
                float.IsNaN(degrees) || float.IsInfinity(degrees)) return;
            scale = Mathf.Clamp(scale * multiplier, .045f, .28f);
            yaw = Mathf.Repeat(yaw + degrees, 360);
            ApplyTransform();
        }

        private void ApplyTransform()
        {
            Machine.transform.localScale = Vector3.one * scale;
            Machine.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        public void RemoveMachine()
        {
            generation++;
            pending = reposition = false;
            if (Machine) { Machine.StopMachine(); Machine.gameObject.SetActive(false); }
            if (location) Destroy(location.gameObject);
            location = null; Machine = null; labels = null;
            scale = .10f; yaw = 0;
        }
    }
}
