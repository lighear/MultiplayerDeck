using System.Collections;
using System.Collections.Generic;
using GameDataEditor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    internal static class FusionCutIn
    {
        private static readonly Color32[] colors = {
            new Color32(214, 103, 62, 255), new Color32(74, 166, 187, 255),
            new Color32(172, 118, 194, 255), new Color32(198, 163, 76, 255) };

        private static RectTransform Rect(string name, Transform parent, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static void Paint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        private static TextMeshProUGUI Label(Transform parent, TMP_FontAsset font, string value, float width, float height,
            float x, float y, bool title)
        {
            var rect = Rect(title ? "Player" : "Skill", parent, width, height);
            rect.anchoredPosition = new Vector2(x, y);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.color = title ? new Color32(255, 247, 224, 255) : new Color32(228, 220, 204, 255);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.fontStyle = title ? FontStyles.Bold | FontStyles.Italic : FontStyles.Italic;
            label.fontWeight = title ? FontWeight.Black : FontWeight.Medium;
            label.characterSpacing = title ? -3 : 3;
            label.enableAutoSizing = true;
            label.fontSizeMax = Mathf.Min(title ? 68 : 24, height * .94f);
            label.fontSizeMin = Mathf.Min(16, label.fontSizeMax);
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.richText = false;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }

        private sealed class Band
        {
            public RectTransform Frame, Portrait;
            public FusionInk Ink;
            public FusionCardArt CardArt;
            public FusionWipe Wipe;
        }

        private static Band Build(Transform root, FusionPart part, int index, float width, float height,
            float viewport, TMP_FontAsset font, float angle, Material cardMaterial)
        {
            var frame = Rect("Panel", root, width, height);
            frame.localRotation = Quaternion.Euler(0, 0, angle);
            var wipe = frame.gameObject.AddComponent<FusionWipe>();
            wipe.raycastTarget = false;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var paper = Rect("Satin", frame, width, height).gameObject.AddComponent<FusionInk>();
            paper.Accent = colors[index % colors.Length];
            paper.raycastTarget = false;
            var illustration = Rect("Skill artwork", frame, viewport * .35f, height);
            illustration.anchoredPosition = new Vector2(-viewport * .34f, 0);
            var cardImage = illustration.gameObject.AddComponent<FusionCardArt>();
            cardImage.Ink = paper;
            cardImage.material = cardMaterial;
            cardImage.raycastTarget = false;
            cardImage.Load(part);
            var art = Rect("Lucy", frame, 600, 600);
            art.localRotation = Quaternion.Euler(0, 0, -angle);
            art.localScale = Vector3.one * Mathf.Clamp(height / 140f, .78f, 1.22f);
            var skin = new GDECharacter_SkinData(part.Skin ?? GDEItemKeys.Character_Skin_Lucy);
            var path = skin.FaceOriginChar_Path;
            if (string.IsNullOrEmpty(path)) path = new GDECharacter_SkinData(GDEItemKeys.Character_Skin_Lucy).FaceOriginChar_Path;
            AddressableLoadManager.Instantiate(path, AddressableLoadManager.ManageType.Stage, art);

            float labelX = -viewport * .15f;
            var name = Label(frame, font, part.PlayerName, viewport * .35f, height * .60f, labelX, height * .105f, true);
            var extrusion = Object.Instantiate(name, frame, false);
            extrusion.rectTransform.SetSiblingIndex(name.transform.GetSiblingIndex());
            extrusion.rectTransform.anchoredPosition += new Vector2(3.4f, -3.4f);
            extrusion.color = Color.Lerp(colors[index % colors.Length], Color.black, .32f);
            name.color = Color.white;
            name.enableVertexGradient = true;
            Color32 ivory = new Color32(255, 251, 233, 255);
            Color tip = Color.Lerp(ivory, colors[index % colors.Length], .37f);
            name.colorGradient = new VertexGradient(Color.white, Color.white, ivory, tip);
            Label(frame, font, part.SkillName, viewport * .35f, height * .25f, labelX + 5f, -height * .275f, false);
            frame.gameObject.SetActive(false);
            return new Band { Frame = frame, Portrait = art, Ink = paper, CardArt = cardImage, Wipe = wipe };
        }

        internal static IEnumerator Show(List<FusionPart> parts)
        {
            if (parts.Count == 0) yield break;
            var owner = BattleSystem.instance;
            var root = new GameObject("FusionCutIn", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            root.transform.SetParent(owner.transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            var group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            Canvas.ForceUpdateCanvases();
            // CanvasScaler can still have its previous scale on its first Update.
            float scale = Mathf.Sqrt(Screen.width / 1600f * (Screen.height / 900f));
            float viewWidth = Screen.width / scale, viewHeight = Screen.height / scale;
            float width = viewWidth * 1.22f;
            float height = Mathf.Min(viewHeight * .176f, viewHeight * .42f / parts.Count);
            float angle = Mathf.Min(7f, Mathf.Atan(.23f * viewHeight / viewWidth) * Mathf.Rad2Deg);
            var bands = new List<Band>();
            var cardMaterial = FusionCardArt.CreateMaterial();
            try
            {
                var shade = Rect("Shade", root.transform, viewWidth * 2, viewHeight * 2);
                Paint(shade, new Color(.025f, .035f, .065f, .54f));
                var font = owner.ActWindow.GetComponentInChildren<TextMeshProUGUI>(true)?.font;
                for (int i = 0; i < parts.Count; i++)
                    bands.Add(Build(root.transform, parts[i], i, width, height, viewWidth, font, angle, cardMaterial));
                float start = Time.unscaledTime;
                const float beat = .12f;
                float duration = beat * (parts.Count - 1) + 1.68f;
                while (Time.unscaledTime - start < duration)
                {
                    float time = Time.unscaledTime - start;
                    group.alpha = Mathf.Clamp01((duration - time) / .065f);
                    for (int i = 0; i < bands.Count; i++)
                    {
                        float age = time - beat * i;
                        if (age < 0) continue;
                        var band = bands[i];
                        band.Frame.gameObject.SetActive(true);
                        float progress = Mathf.Clamp01(age / .21f);
                        band.Wipe.Reveal(progress * (2f - progress));
                        float exit = Mathf.Clamp01((time - duration + .105f) / .105f);
                        float x = -exit * exit * viewWidth * .28f;
                        band.Frame.anchoredPosition = new Vector2(x,
                            (parts.Count * .5f - i - .5f) * (height + 2) + x * Mathf.Tan(angle * Mathf.Deg2Rad));
                        band.Portrait.anchoredPosition = new Vector2(viewWidth * (.225f - .05f * (i % 2)) - age * 68, height * .06f);
                        if (band.Ink.Sweep(age)) band.CardArt.SetVerticesDirty();
                    }
                    yield return null;
                }
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(cardMaterial);
            }
        }
    }

    internal sealed class FusionCardArt : Image
    {
        internal FusionInk Ink;
        private const float MaxGain = 1.5f;

        internal static Material CreateMaterial()
        {
            // UI vertices store 8-bit colors. The material provides headroom above the original sprite brightness.
            var material = new Material(Graphic.defaultGraphicMaterial);
            material.SetVector("_Color", new Vector4(MaxGain, MaxGain, MaxGain, 1));
            return material;
        }

        internal void Load(FusionPart part)
        {
            var skill = new GDESkillData(part.Key);
            var images = string.IsNullOrEmpty(part.ArtworkVariant) ? null : new GDEVFXSkillData(part.ArtworkVariant).SkillImage_Path;
            string path = images != null && images.Count > 0 ? images[0] : null;
            if (string.IsNullOrEmpty(path) && images != null && images.Count > 1) path = images[1];
            if (string.IsNullOrEmpty(path)) path = skill.Image_0_Path;
            if (string.IsNullOrEmpty(path)) path = skill.Image_1_Path;
            if (!string.IsNullOrEmpty(path)) AddressableLoadManager.LoadAsyncAction(path, AddressableLoadManager.ManageType.Stage, this);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (sprite == null) return;
            var r = rectTransform.rect;
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            float aspect = sprite.rect.width / sprite.rect.height;
            // Keep at least three quarters of the illustration's height in a four-player strip.
            float width = Mathf.Min(r.width, r.height * aspect * 1.33f);
            r.width = width;
            float ratio = r.width / (r.height * aspect);
            var crop = new Vector2(Mathf.Min(1, ratio), Mathf.Min(1, 1 / ratio));
            var panel = Ink.rectTransform.rect;
            float panelLeft = rectTransform.anchoredPosition.x + r.xMin;
            const int columns = 18, rows = 8;
            for (int row = 0; row <= rows; row++)
            {
                float y = (float)row / rows;
                float verticalFade = Mathf.SmoothStep(0, 1, Mathf.Min(y, 1 - y) / .23f);
                float ridge = Ink.Ridge(y);
                float spread = FusionInk.Spread(y);
                for (int column = 0; column <= columns; column++)
                {
                    float x = (float)column / columns;
                    float alpha = verticalFade * Mathf.SmoothStep(0, 1, (1 - x) / .38f);
                    var sample = new Vector2(Mathf.Lerp(uv.x, uv.z, .5f + (x - .5f) * crop.x),
                        Mathf.Lerp(uv.y, uv.w, .5f + (y - .5f) * crop.y));
                    float u = (panelLeft + x * r.width - panel.xMin) / panel.width;
                    float light = Ink.Reflection((u - ridge) / spread, y);
                    var tint = new Color((1f + .50f * light) / MaxGain, (1f + .45f * light) / MaxGain,
                        (1f + .36f * light) / MaxGain, alpha);
                    mesh.AddVert(new Vector2(r.xMin + x * r.width, r.yMin + y * r.height), tint, sample);
                    if (column == 0 || row == 0) continue;
                    int tr = row * (columns + 1) + column;
                    int br = tr - columns - 1;
                    mesh.AddTriangle(br - 1, tr - 1, tr);
                    mesh.AddTriangle(br - 1, tr, br);
                }
            }
        }
    }

    // The mask stays on a full-size rotated panel. Its leading edge reveals the art
    // in place, starting beyond the upper-right end and crossing to the lower left.
    internal sealed class FusionWipe : MaskableGraphic
    {
        private float progress;
        internal void Reveal(float value)
        {
            if (progress == value) return;
            progress = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (progress <= 0) return;
            var r = rectTransform.rect;
            float skew = r.height * .42f;
            float front = Mathf.Lerp(r.xMax, r.xMin - skew, progress);
            mesh.AddVert(new Vector2(Mathf.Max(r.xMin, front), r.yMin), Color.white, Vector2.zero);
            mesh.AddVert(new Vector2(Mathf.Clamp(front + skew, r.xMin, r.xMax), r.yMax), Color.white, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax, r.yMax), Color.white, Vector2.zero);
            mesh.AddVert(new Vector2(r.xMax, r.yMin), Color.white, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
        }
    }

    internal sealed class FusionInk : MaskableGraphic
    {
        internal Color Accent;
        private float sweep, travel, centre, strength;
        private static Texture2D fabric;
        private static readonly Color Night = new Color32(17, 22, 37, 255);
        private static readonly Color Paper = new Color32(254, 228, 178, 255);

        // Bake the fixed folds and fine fibres once. All bands share the same small texture.
        public override Texture mainTexture => fabric != null ? fabric : (fabric = CreateFabric());

        private static float Fold(float y) => .12f * (y - .45f) * (y - .45f) - .13f * y;

        private static Texture2D CreateFabric()
        {
            const int width = 512, height = 128;
            var pixels = new Color32[width * height];
            var grain = new System.Random(407);
            for (int row = 0; row < height; row++)
            {
                float v = (row + .5f) / height;
                float fibre = (float)grain.NextDouble() - .5f;
                for (int col = 0; col < width; col++)
                {
                    float u = (col + .5f) / width;
                    float bend = u - Fold(v) + .035f * Mathf.Sin(5f * u + 2.2f * v);
                    float silk = .76f + .15f * Mathf.Sin(9.5f * bend - .9f) + .055f * Mathf.Sin(18f * bend);
                    float selvedge = Mathf.Abs(2f * v - 1f);
                    silk -= .10f * selvedge * selvedge;
                    silk += fibre * .035f + ((float)grain.NextDouble() - .5f) * .028f;
                    // Cool shadows give the dyed fabric depth even after the reflection has passed.
                    pixels[row * width + col] = new Color(silk, silk + .025f, silk + .09f * (1 - silk));
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false) {
                name = "Fusion satin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        internal bool Sweep(float age)
        {
            float next = Mathf.Clamp01(age / 1.18f);
            if (sweep == next) return false;
            sweep = next;
            travel = Mathf.Lerp(sweep, Mathf.SmoothStep(0, 1, sweep), .55f);
            centre = Mathf.Lerp(1.27f, -.27f, travel);
            strength = sweep >= 1f ? 0f : Mathf.Sin(Mathf.PI * sweep);
            SetVerticesDirty();
            return true;
        }

        internal float Ridge(float y) => centre + Fold(y) + .035f * Mathf.Sin(travel * 5f + y * 3f);

        internal static float Spread(float y) => Mathf.Lerp(.25f, .16f, y);

        internal float Reflection(float distance, float y)
        {
            float soft = Mathf.Max(0, 1f - distance * distance);
            return strength * soft * soft * soft * (.78f + .22f * y);
        }

        private static void Strip(VertexHelper mesh, Rect r, float x0, float x1, float y0, float y1,
            Color left, Color right)
        {
            int n = mesh.currentVertCount;
            var bl = new Vector2(x0, y0);
            var tl = new Vector2(x0, y1);
            var tr = new Vector2(x1, y1);
            var br = new Vector2(x1, y0);
            mesh.AddVert(bl, left, Rect.PointToNormalized(r, bl));
            mesh.AddVert(tl, left, Rect.PointToNormalized(r, tl));
            mesh.AddVert(tr, right, Rect.PointToNormalized(r, tr));
            mesh.AddVert(br, right, Rect.PointToNormalized(r, br));
            mesh.AddTriangle(n, n + 1, n + 2);
            mesh.AddTriangle(n, n + 2, n + 3);
        }

        private void Reflect(VertexHelper mesh, Rect r)
        {
            if (sweep <= 0 || sweep >= 1) return;
            const int rows = 8, columns = 18;
            int start = mesh.currentVertCount;
            Color sheen = Color.Lerp(Accent, Paper, .78f);
            for (int row = 0; row <= rows; row++)
            {
                float v = (float)row / rows;
                float ridge = Ridge(v);
                float spread = Spread(v);
                for (int col = 0; col <= columns; col++)
                {
                    float d = 2f * col / columns - 1f;
                    float u = ridge + spread * d;
                    sheen.a = .38f * Reflection(d, v);
                    mesh.AddVert(new Vector2(r.xMin + u * r.width, r.yMin + v * r.height), sheen, new Vector2(u, v));
                    if (row == 0 || col == 0) continue;
                    int tr = start + row * (columns + 1) + col;
                    int br = tr - columns - 1;
                    mesh.AddTriangle(br - 1, tr - 1, tr);
                    mesh.AddTriangle(br - 1, tr, br);
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = rectTransform.rect;
            var shadow = Color.Lerp(Night, Accent, .34f);
            var gleam = Color.Lerp(Accent, Paper, .17f);
            Strip(mesh, r, r.xMin, -r.width * .09f, r.yMin, r.yMax, Night, shadow);
            Strip(mesh, r, -r.width * .09f, r.width * .23f, r.yMin, r.yMax, shadow, gleam);
            Strip(mesh, r, r.width * .23f, r.xMax, r.yMin, r.yMax, gleam, Color.Lerp(shadow, Accent, .55f));
            Reflect(mesh, r);
            Strip(mesh, r, r.xMin, r.xMax, r.yMax - 1.8f, r.yMax, Accent, Paper);
            Strip(mesh, r, r.xMin, r.xMax, r.yMin, r.yMin + 2, Night, Accent);
            Strip(mesh, r, -r.width * .31f, -r.width * .055f, r.yMin + 3, r.yMin + 4.2f, Paper, shadow);
        }
    }
}
