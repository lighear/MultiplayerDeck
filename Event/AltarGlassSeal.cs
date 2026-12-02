using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    internal sealed class AltarGlassSeal : MaskableGraphic
    {
        private static readonly Color32 Light = new Color32(217, 252, 255, 220);
        private static readonly Color32 Edge = new Color32(94, 166, 185, 210);
        private static readonly Color32 Shadow = new Color32(27, 60, 78, 210);
        private float sweep;

        internal static void Attach(Transform slot)
        {
            var pane = new GameObject("Altar glass seal", typeof(RectTransform), typeof(AltarGlassSeal)).GetComponent<AltarGlassSeal>();
            var rect = pane.rectTransform;
            rect.SetParent(slot, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one;
            rect.offsetMax = -Vector2.one;
            pane.raycastTarget = false;
        }

        private void Update()
        {
            // Pause between passes. Shared slots can be rebuilt without restarting the reflection.
            float phase = Mathf.Min(1f, Mathf.Repeat(Time.unscaledTime, 3f) / 1.45f);
            float next = Mathf.Lerp(-0.66f, 1.18f, phase);
            if (next == sweep) return;
            sweep = next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            var tint = new Color32(115, 191, 212, 52);
            var clear = new Color32(203, 242, 255, 18);
            var shine = new Color32(242, 255, 255, 118);
            var glow = new Color32(224, 251, 255, 0);

            // Four bevels around a transparent pane, with a soft face reflection underneath the moving light.
            Quad(mesh, rect, 0,0, 1,0, 1,1, 0,1, clear, tint);
            Quad(mesh, rect, 0,1, 1,1, .94f,.94f, .06f,.94f, Light, Edge);
            Quad(mesh, rect, 0,0, 0,1, .06f,.94f, .06f,.06f, Edge, Light);
            Quad(mesh, rect, 1,0, 0,0, .06f,.06f, .94f,.06f, Shadow, Edge);
            Quad(mesh, rect, 1,1, 1,0, .94f,.06f, .94f,.94f, Edge, Shadow);
            Stripe(mesh, rect, -.33f, -.12f, new Color32(211, 247, 255, 48), clear);
            Stripe(mesh, rect, sweep - .15f, sweep, glow, shine);
            Stripe(mesh, rect, sweep, sweep + .045f, shine, glow);
            Stripe(mesh, rect, sweep + .08f, sweep + .1f, glow, shine);
        }

        // A diagonal crosses the pane at x = offset + slope * y. Split at its two corner crossings
        // so even the wide part of the reflection stays inside the square without a separate mask.
        private static void Stripe(VertexHelper mesh, Rect rect, float start, float end, Color a, Color b)
        {
            const float slope = .6f;
            float left = Mathf.Max(start, -slope);
            float right = Mathf.Min(end, 1f);
            while (left < right)
            {
                float limit = left < 0 ? 0 : left < 1f - slope ? 1f - slope : 1f;
                float next = Mathf.Min(right, limit);
                float lo = Mathf.Max(0, -left / slope), hi = Mathf.Min(1, (1-left) / slope);
                float lo2 = Mathf.Max(0, -next / slope), hi2 = Mathf.Min(1, (1-next) / slope);
                Quad(mesh, rect, left+slope*lo,lo, left+slope*hi,hi, next+slope*hi2,hi2, next+slope*lo2,lo2,
                    Color.Lerp(a,b,(left-start)/(end-start)), Color.Lerp(a,b,(next-start)/(end-start)));
                left = next;
            }
        }

        private static void Quad(VertexHelper mesh, Rect rect, float x0, float y0, float x1, float y1,
            float x2, float y2, float x3, float y3, Color a, Color b)
        {
            int first = mesh.currentVertCount;
            Add(x0, y0, a); Add(x1, y1, a); Add(x2, y2, b); Add(x3, y3, b);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
            void Add(float x, float y, Color c) =>
                mesh.AddVert(new Vector2(rect.xMin + rect.width*x, rect.yMin + rect.height*y), c, Vector2.zero);
        }
    }
}
