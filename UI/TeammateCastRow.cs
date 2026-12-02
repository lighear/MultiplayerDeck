using MultiplayerDeck.Network;
using ChronoArkMod;
using GameDataEditor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    internal sealed class TeammateCastRow : MonoBehaviour
    {
        private CanvasGroup fade;
        private float started;

        internal static void Show(BattleActWindow window, RemotePlayer sender, string skill, string key)
        {
            if (window?.CastingGroup == null || window.Window?.SkillButton == null) return;
            var template = window.Window.SkillButton.GetComponentInChildren<SkillButton>(true);
            if (template == null) return;
            var parent = window.CastingGroup.transform;
            var rows = parent.GetComponentsInChildren<TeammateCastRow>();
            if (rows.Length >= 3) Destroy(rows[0].gameObject);
            var root = new GameObject("Teammate cast", typeof(RectTransform), typeof(LayoutElement), typeof(CanvasGroup));
            root.transform.SetParent(parent, false);
            var size = ((RectTransform)window.Window.SkillButton.transform).rect.size;
            var layout = root.GetComponent<LayoutElement>();
            layout.preferredWidth = size.x;
            layout.preferredHeight = size.y;
            ((RectTransform)root.transform).sizeDelta = size;
            var row = root.AddComponent<TeammateCastRow>();
            row.fade = root.GetComponent<CanvasGroup>();
            row.fade.blocksRaycasts = row.fade.interactable = false;
            row.started = Time.unscaledTime;

            // Use only graphics from the casting prefab. A live SkillButton participates in targeting and casting.
            Picture(root.transform, template.Window.sprite, 0, 0, 390, 54);
            var clip = Box(root.transform, "Art crop", 78, 0, 195, 41);
            clip.gameObject.AddComponent<RectMask2D>();
            var art = Picture(clip, template.DefaultSkillSprite_button, 0, 0, 220, 140);
            string path = string.IsNullOrEmpty(key) ? null : new GDESkillData(key).Image_1_Path;
            if (!string.IsNullOrEmpty(path)) AddressableLoadManager.LoadAsyncAction(path, AddressableLoadManager.ManageType.Battle, art);
            art.color = new Color(.79f, .79f, .79f);
            if (sender?.pixmap != null)
            {
                var face = Box(root.transform, "Avatar", -164, 0, 41, 41).gameObject.AddComponent<RawImage>();
                face.texture = sender.pixmap;
                face.raycastTarget = false;
            }
            else
            {
                var icon = Picture(root.transform, null, -164, 0, 39, 39);
                var iconPath = ModManager.getModInfo("MultiplayerDeck").assetInfo.ImageFromFile("MultiplayerSkill.png");
                AddressableLoadManager.LoadAsyncAction(iconPath, AddressableLoadManager.ManageType.Battle, icon);
                icon.preserveAspect = true;
            }
            Picture(root.transform, template.FaceLine.sprite, -137, 0, 16, 42);
            row.Label(template.Name, sender?.userName, 11, 15, new Color(.66f,.93f,.92f));
            row.Label(template.Name, skill, -8, 23, Color.white);
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static Image Picture(Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            var graphic = Box(parent, "Artwork", x, y, w, h).gameObject.AddComponent<Image>();
            graphic.sprite = sprite;
            graphic.raycastTarget = false;
            return graphic;
        }

        private void Label(TextMeshProUGUI native, string value, int y, int size, Color color)
        {
            var label = Box(transform, "Label", 20, y, 296, size + 4).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = native.font;
            label.fontSharedMaterial = native.fontSharedMaterial;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = label.richText = label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.text = value;
        }

        private void Update()
        {
            float age = Time.unscaledTime - started;
            fade.alpha = Mathf.Clamp01(Mathf.Min(age / .12f, (4f - age) / .35f));
            if (age >= 4f) Destroy(gameObject);
        }
    }
}
