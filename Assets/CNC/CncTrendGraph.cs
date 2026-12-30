using System;
using UnityEngine;
using UnityEngine.UI;

namespace CncTwin
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CncTrendGraph : MaskableGraphic
    {
        public const int Capacity = 301;
        public const float Interval = 0.2f;
        public static readonly string[] Titles = { "Temperature · °C", "Vibration · mm/s", "Spindle · RPM",
            "Motor current · A", "Tool wear · %", "Cutting force · N", "Coolant · %" };
        public static readonly float[] Limits = { 150, 20, 6000, 45, 100, 1200, 100 };
        private static readonly float[] Warning = { 60, 3.5f, -1, 15, 45, 490, 30 };
        private static readonly float[] Critical = { 78, 6, -1, 23, 75, 650, 15 };
        private readonly CncSensorSample[] history = new CncSensorSample[Capacity];
        private int head;
        public int Count { get; private set; }
        public int Sensor { get; private set; }

        public void Push(CncSensorSample reading)
        {
            history[head] = reading;
            head = (head + 1) % Capacity;
            Count = Mathf.Min(Count + 1, Capacity);
            SetVerticesDirty();
        }

        public void Choose(int direction)
        {
            Sensor = (Sensor + direction + Titles.Length) % Titles.Length;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            var grid = new Color32(45, 68, 81, 255);
            for (int i = 0; i <= 4; i++)
            {
                float x = rect.xMin + rect.width * i / 4f;
                float y = rect.yMin + rect.height * i / 4f;
                Line(mesh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), grid, 1);
                Line(mesh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), grid, 1);
            }
            Threshold(mesh, rect, Warning[Sensor], new Color32(246, 187, 85, 255));
            Threshold(mesh, rect, Critical[Sensor], new Color32(244, 105, 110, 255));
            for (int i = 1; i < Count; i++)
                Line(mesh, Point(rect, i - 1), Point(rect, i), new Color32(90, 241, 190, 255), 2);
        }

        private Vector2 Point(Rect rect, int index)
        {
            var sample = history[(head - Count + index + Capacity) % Capacity];
            float value = Sensor switch
            {
                0 => sample.Temperature, 1 => sample.Vibration, 2 => sample.Rpm, 3 => sample.Current,
                4 => sample.Wear, 5 => sample.Force, _ => sample.Coolant
            };
            return new Vector2(rect.xMax - rect.width * (Count - 1 - index) / (Capacity - 1),
                rect.yMin + rect.height * Mathf.Clamp01(value / Limits[Sensor]));
        }

        private void Threshold(VertexHelper mesh, Rect rect, float value, Color32 tint)
        {
            if (value < 0) return;
            float y = rect.yMin + rect.height * value / Limits[Sensor];
            for (int i = 0; i < 20; i++)
                Line(mesh, new Vector2(rect.xMin + rect.width * i / 20f, y),
                    new Vector2(rect.xMin + rect.width * (i + 0.6f) / 20f, y), tint, 1);
        }

        private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, Color32 tint, float width)
        {
            Vector2 d = b - a;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
            int offset = mesh.currentVertCount;
            mesh.AddVert(a - n, tint, Vector2.zero);
            mesh.AddVert(a + n, tint, Vector2.zero);
            mesh.AddVert(b + n, tint, Vector2.zero);
            mesh.AddVert(b - n, tint, Vector2.zero);
            mesh.AddTriangle(offset, offset + 1, offset + 2);
            mesh.AddTriangle(offset, offset + 2, offset + 3);
        }
    }
}
