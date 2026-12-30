using UnityEngine;

namespace CncTwin
{
    public sealed class CncFaultHighlight : MonoBehaviour
    {
        [SerializeField] private CncLiveInference source;
        [SerializeField] private Renderer[] components;
        [SerializeField, Min(1)] private int consecutive = 2;
        private static readonly int ColorProperty = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock original, highlight;
        private CncFault pending;
        private int runs;
        private Renderer selected;
        public CncFault Highlighted { get; private set; }
        public void Configure(CncLiveInference model, Renderer[] parts) { source = model; components = parts; }

        private void OnEnable()
        {
            original = new MaterialPropertyBlock();
            highlight = new MaterialPropertyBlock();
            source.Updated += Refresh;
        }

        private void OnDisable()
        {
            if (source) source.Updated -= Refresh;
            Apply(CncFault.Normal);
        }

        private void Refresh()
        {
            if (source.Availability != "Available")
            {
                runs = 0;
                Apply(CncFault.Normal);
                return;
            }
            var fault = source.Prediction;
            runs = fault == pending ? Mathf.Min(runs + 1, consecutive) : 1;
            pending = fault;
            if (runs >= consecutive && fault != Highlighted) Apply(fault);
        }

        private void Apply(CncFault fault)
        {
            if (selected) selected.SetPropertyBlock(original.isEmpty ? null : original);
            selected = fault == CncFault.Normal ? null : components[(int)fault];
            Highlighted = fault;
            if (!selected) return;
            original.Clear();
            highlight.Clear();
            selected.GetPropertyBlock(original);
            selected.GetPropertyBlock(highlight);
            highlight.SetColor(ColorProperty, new Color(1f, .39f, .09f));
            selected.SetPropertyBlock(highlight);
        }
    }
}
