using System.Linq;
using UnityEngine;

namespace CncTwin.AR
{
    public sealed class CncArLabels : MonoBehaviour
    {
        private Transform[] parts;
        private TextMesh[] text;
        private Renderer glass;
        private CncTelemetry telemetry;
        private CncLiveInference model;
        private float refreshAt;
        private static readonly string[] Names = { "Spindle Housing", "Spindle Bearing Housing", "End Mill",
            "Spindle Motor Front Cover", "Coolant Reservoir" };

        private static readonly Vector3[] Offsets = { new(-1.04f,.18f,-.58f), new(.78f,-.08f,-.78f),
            new(-.68f,-.10f,-.66f), new(.87f,.26f,-.54f), new(-.08f,.24f,-.42f) };

        private void Awake()
        {
            telemetry = GetComponent<CncTelemetry>();
            model = GetComponent<CncLiveInference>();
            var children = GetComponentsInChildren<Transform>(true);
            glass = children.FirstOrDefault(t => t.name == "Safety Glass")?.GetComponent<Renderer>();
            parts = Names.Select(name => children.FirstOrDefault(t => t.name == name)).ToArray();
            text = new TextMesh[parts.Length];
            for (int i = 0; i < text.Length; i++)
            {
                var label = new GameObject("AR " + Names[i]);
                label.transform.SetParent(transform, false);
                text[i] = label.AddComponent<TextMesh>();
                text[i].font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.GetComponent<MeshRenderer>().sharedMaterial = text[i].font.material;
                text[i].fontSize = 54;
                text[i].characterSize = .032f;
                text[i].anchor = TextAnchor.MiddleCenter;
                text[i].color = new Color(.7f, 1f, .87f);
            }
        }

        public void Render(Camera view, bool visible, bool hideGuard)
        {
            if (glass) glass.enabled = !hideGuard;
            bool refresh = Time.unscaledTime >= refreshAt;
            var r = telemetry.Reading;
            for (int i = 0; i < text.Length; i++)
            {
                text[i].gameObject.SetActive(visible && parts[i]);
                if (!visible || !parts[i]) continue;
                text[i].transform.SetPositionAndRotation(
                    parts[i].position + transform.TransformVector(Offsets[i]),
                    view.transform.rotation);
                if (!refresh) continue;
                bool predicted = model.Availability == "Available" && (int)model.Prediction == i + 1;
                text[i].color = predicted ? new Color(1, .56f, .24f) : new Color(.7f, 1f, .87f);
                text[i].text = i switch
                {
                    0 => $"Spindle  {r.Temperature:F1} °C  /  {r.Rpm:F0} RPM",
                    1 => $"Bearing  {r.Vibration:F2} mm/s",
                    2 => $"Tool  {r.Wear:F1}%  /  {r.Force:F0} N",
                    3 => $"Motor  {r.Current:F1} A",
                    _ => $"Coolant  {r.Coolant:F0}%"
                };
                if (predicted) text[i].text += "\nAI: " + CncTelemetryPanel.FaultNames[(int)model.Prediction];
            }
            if (refresh) refreshAt = Time.unscaledTime + .25f;
        }
    }
}
