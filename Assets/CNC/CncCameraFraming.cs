using UnityEngine;

namespace CncTwin
{
    [RequireComponent(typeof(Camera))]
    public sealed class CncCameraFraming : MonoBehaviour
    {
        public const float MinimumViewSize = 2.83f;
        private Camera viewCamera;
        private Vector3 home;
        private Quaternion homeRotation;
        private float zoom = 1f;
        public float Zoom => zoom;

        private void Awake()
        {
            viewCamera = GetComponent<Camera>();
            home = transform.position;
            homeRotation = transform.rotation;
        }

        public void Orbit(float degrees) =>
            transform.RotateAround(new Vector3(0.24f, 2.22f, 0.04f), Vector3.up, degrees);

        public void AdjustZoom(float steps) => zoom = Mathf.Clamp(zoom - steps * 0.08f, 0.68f, 1.45f);

        public void ResetView()
        {
            transform.SetPositionAndRotation(home, homeRotation);
            zoom = 1f;
        }

        private void LateUpdate()
        {
            if (viewCamera.pixelRect.Contains(Input.mousePosition) &&
                !(UnityEngine.EventSystems.EventSystem.current?.IsPointerOverGameObject() ?? false))
            {
                if (Input.GetMouseButton(1)) Orbit(Input.GetAxisRaw("Mouse X") * 3.5f);
                if (Input.mouseScrollDelta.y != 0f) AdjustZoom(Input.mouseScrollDelta.y);
            }
            float viewportAspect = (float)viewCamera.pixelWidth / Mathf.Max(1, viewCamera.pixelHeight);
            viewCamera.orthographicSize = Mathf.Max(MinimumViewSize, 3.25f / Mathf.Max(0.1f, viewportAspect)) * zoom;
        }
    }
}
