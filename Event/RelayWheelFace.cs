using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // The casino frame and bulbs come from the prefab. Its painted face has fixed wedges.
    internal sealed class RelayWheelFace : MaskableGraphic
    {
        // One family per tier. Keep neighbouring prizes distinct within that material.
        private static readonly int[][] PrizeColors = {
            new[] { 0xB39279, 0xA17D68, 0xC2A487, 0x947262, 0xBA9273 }, // unvarnished wood
            new[] { 0xAABAC5, 0x839BAA, 0xBFCCD2 },                    // silver
            new[] { 0x469780, 0x72B18C, 0x388378, 0x589D8D },          // jade
            new[] { 0x487CB7, 0x649DCF, 0x456AA8, 0x568EBF },          // sapphire
            new[] { 0x9767B4, 0xB887C7, 0x8157A3, 0xA173BD },          // amethyst
            new[] { 0xD4A245, 0xF2CC78, 0xBC8538 }                     // gold
        };
        private static readonly int[] TrimColors = { 0xB99C80, 0xE1EBEE, 0xACDAC1, 0xB9DDF5, 0xE5BFF2, 0xFFF0BC };
        private static readonly Color MissColor = new Color32(73, 69, 81, 255);
        private static Color32 Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        private RelayRouletteState layout;
        private RelayWheelHighlight prizeLight, missLight;
        private int active = -2;
        internal float Radius => rectTransform.rect.width * 0.5f;

        internal static RelayWheelFace Create(RectTransform main, RelayRouletteState state)
        {
            var face = new GameObject("Relay wheel face", typeof(RectTransform), typeof(RelayWheelFace)).GetComponent<RelayWheelFace>();
            face.rectTransform.SetParent(main, false);
            // The painted disc occupies 764 units of the native 1012-unit frame.
            face.rectTransform.sizeDelta = Vector2.one * (main.rect.width * (764f / 1012f));
            face.transform.SetSiblingIndex(main.Find("CenterCircle").GetSiblingIndex());
            face.raycastTarget = false;
            face.layout = state;
            int width = RelayRoulette.PrizeWidth(state);
            face.prizeLight = RelayWheelHighlight.Create(face.rectTransform, width);
            int prizeArea = width * state.Prizes.Length;
            if (prizeArea < RelayRoulette.Circle)
            {
                face.missLight = RelayWheelHighlight.Create(face.rectTransform, RelayRoulette.Circle - prizeArea);
                face.missLight.rectTransform.localRotation = Quaternion.Euler(0, 0, -360f * prizeArea / RelayRoulette.Circle);
            }
            return face;
        }

        internal static Vector2 Direction(float tick)
        {
            float radians = tick * (2f * Mathf.PI / RelayRoulette.Circle);
            return new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
        }

        internal void Highlight(int prize)
        {
            if (prize == active) return;
            active = prize;
            prizeLight.canvasRenderer.SetAlpha(prize >= 0 ? 1f : 0f);
            if (missLight != null) missLight.canvasRenderer.SetAlpha(prize < 0 ? 1f : 0f);
            if (prize >= 0)
                prizeLight.rectTransform.localRotation = Quaternion.Euler(0, 0, -360f * prize * RelayRoulette.PrizeWidth(layout) / RelayRoulette.Circle);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (layout == null) return;
            int width = RelayRoulette.PrizeWidth(layout);
            int tier = RelayRoulette.Level(layout.Round) - 1;
            var palette = PrizeColors[tier];
            int start = 0;
            for (int i = 0; i < layout.Prizes.Length; i++, start += width)
                DrawSector(mesh, start, start + width, Rgb(palette[i]), Rgb(TrimColors[tier]));
            if (start < RelayRoulette.Circle)
                DrawSector(mesh, start, RelayRoulette.Circle, MissColor, MissColor);
        }

        private void DrawSector(VertexHelper mesh, int start, int end, Color color, Color trim)
        {
            float radius = Radius;
            Color edge = Color.Lerp(color, Color.black, 0.55f);
            Color outer = Color.Lerp(color, Color.black, 0.12f);
            int steps = Mathf.CeilToInt((end - start) * 180f / RelayRoulette.Circle);
            for (int i = 0; i <= steps; i++)
            {
                var radial = Direction(Mathf.Lerp(start, end, (float)i / steps)) * radius;
                mesh.AddVert(Vector2.zero, edge, Vector2.zero);
                mesh.AddVert(radial * 0.71f, color, Vector2.zero);
                mesh.AddVert(radial * 0.72f, outer, Vector2.zero);
                mesh.AddVert(radial * 0.94f, outer, Vector2.zero);
                mesh.AddVert(radial * 0.951f, trim, Vector2.zero);
                mesh.AddVert(radial * 0.967f, trim, Vector2.zero);
                mesh.AddVert(radial, edge, Vector2.zero);
                if (i == 0) continue;
                const int verticesPerRay = 7;
                int v = mesh.currentVertCount - 2 * verticesPerRay;
                for (int ring = 0; ring < verticesPerRay - 1; ring++, v++)
                {
                    mesh.AddTriangle(v, v + 1, v + verticesPerRay + 1);
                    mesh.AddTriangle(v, v + verticesPerRay + 1, v + verticesPerRay);
                }
            }
            Vector2 endPoint = Direction(start) * radius;
            Vector2 offset = new Vector2(endPoint.y, -endPoint.x).normalized * 1.8f;
            int line = mesh.currentVertCount;
            mesh.AddVert(Vector2.zero, edge, Vector2.zero);
            mesh.AddVert(endPoint - offset, edge, Vector2.zero);
            mesh.AddVert(endPoint + offset, edge, Vector2.zero);
            mesh.AddTriangle(line, line + 1, line + 2);
        }
    }

    // All prizes have the same width. Rotate a single prebuilt ring segment over the static face.
    internal sealed class RelayWheelHighlight : MaskableGraphic
    {
        private int width;

        internal static RelayWheelHighlight Create(RectTransform parent, int width)
        {
            var light = new GameObject("Sector highlight", typeof(RectTransform), typeof(RelayWheelHighlight)).GetComponent<RelayWheelHighlight>();
            light.rectTransform.SetParent(parent, false);
            light.rectTransform.sizeDelta = parent.sizeDelta;
            light.raycastTarget = false;
            light.width = width;
            return light;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            int steps = Mathf.Max(1, Mathf.CeilToInt(width * 180f / RelayRoulette.Circle));
            var tint = new Color32(255, 255, 255, 60);
            for (int i = 0; i <= steps; i++)
            {
                var radial = RelayWheelFace.Direction(width * (float)i / steps) * (rectTransform.rect.width * 0.5f);
                mesh.AddVert(radial * 0.72f, tint, Vector2.zero);
                mesh.AddVert(radial * 0.94f, tint, Vector2.zero);
                if (i == 0) continue;
                int v = i * 2 - 2;
                mesh.AddTriangle(v, v + 1, v + 3);
                mesh.AddTriangle(v, v + 3, v + 2);
            }
        }
    }

    internal sealed class RelayWheelPointer : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float rim = rectTransform.rect.height / 2f;
            Triangle(mesh, rim, 14f, 39f, new Color32(64, 36, 38, 255));
            Triangle(mesh, rim - 2f, 10f, 30f, new Color32(255, 233, 169, 255));
        }

        private static void Triangle(VertexHelper mesh, float rim, float halfWidth, float length, Color32 color)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(new Vector2(-halfWidth, rim), color, Vector2.zero);
            mesh.AddVert(new Vector2(halfWidth, rim), color, Vector2.zero);
            mesh.AddVert(new Vector2(0, rim - length), color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
        }
    }
}
