using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    internal sealed class AltarGlassSeal : MaskableGraphic
    {
        private static readonly Color32 Light = new Color32(217, 252, 255, 220);
        private static readonly Color32 Edge = new Color32(94, 166, 185, 210);
        private static readonly Color32 Shadow = new Color32(27, 60, 78, 210);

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

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            var tint = new Color32(115, 191, 212, 52);
            var clear = new Color32(203, 242, 255, 18);

            // Four bevels around a transparent pane, with a soft face reflection on the glass.
            Quad(mesh, rect, 0,0, 1,0, 1,1, 0,1, clear, tint);
            Quad(mesh, rect, 0,1, 1,1, .94f,.94f, .06f,.94f, Light, Edge);
            Quad(mesh, rect, 0,0, 0,1, .06f,.94f, .06f,.06f, Edge, Light);
            Quad(mesh, rect, 1,0, 0,0, .06f,.06f, .94f,.06f, Shadow, Edge);
            Quad(mesh, rect, 1,1, 1,0, .94f,.06f, .94f,.94f, Edge, Shadow);
            Quad(mesh, rect, 0,.55f, .27f,1, .48f,1, 0,.20f, new Color32(211, 247, 255, 48), clear);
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
