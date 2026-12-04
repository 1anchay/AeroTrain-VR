using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TelemetryPlot : MaskableGraphic
    {
        IReadOnlyList<BatteryReading> first, second;
        int firstCount = -1, secondCount = -1;
        bool power;
        float scale, duration;

        protected TelemetryPlot() => useLegacyMeshGeneration = false;

        public void SetSeries(IReadOnlyList<BatteryReading> primary, IReadOnlyList<BatteryReading> comparison,
            bool showPower, float maximum, float seconds = 0)
        {
            if (ReferenceEquals(first, primary) && ReferenceEquals(second, comparison) &&
                firstCount == primary.Count && secondCount == (comparison?.Count ?? 0) &&
                power == showPower && scale == maximum && duration == seconds) return;
            first = primary;
            second = comparison;
            firstCount = primary.Count;
            secondCount = comparison?.Count ?? 0;
            power = showPower;
            scale = maximum;
            duration = seconds;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            var grid = new Color(.22f, .3f, .38f, .9f);
            for (int i = 0; i <= 4; i++)
            {
                float y = r.yMin + r.height * i / 4;
                Line(mesh, new Vector2(r.xMin, y), new Vector2(r.xMax, y), grid, 1);
            }
            if (first == null || first.Count == 0) return;
            double end = Math.Max(1, duration > 0 ? duration : first[first.Count - 1].seconds);
            Plot(mesh, first, r, end, new Color(.32f, .8f, .94f));
            if (second != null) Plot(mesh, second, r, end, new Color(1, .68f, .30f));
        }

        void Plot(VertexHelper mesh, IReadOnlyList<BatteryReading> values, Rect r, double end, Color color)
        {
            int stride = Math.Max(1, values.Count / 160);
            for (int i = 0; i < values.Count - 1; i += stride)
                Line(mesh, Point(values[i], r, end), Point(values[Math.Min(i + stride, values.Count - 1)], r, end), color, 2);
        }

        Vector2 Point(BatteryReading sample, Rect r, double end) => new(
            r.xMin + r.width * (float)(sample.seconds / end),
            r.yMin + r.height * Mathf.Clamp01((float)(power ? sample.watts : sample.chargePercent) / scale));

        static void Line(VertexHelper mesh, Vector2 a, Vector2 b, Color color, float width)
        {
            var d = (b - a).normalized * width * .5f;
            Vector2 n = new(-d.y, d.x);
            int index = mesh.currentVertCount;
            mesh.AddVert(a - n, color, Vector2.zero);
            mesh.AddVert(a + n, color, Vector2.zero);
            mesh.AddVert(b + n, color, Vector2.zero);
            mesh.AddVert(b - n, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
