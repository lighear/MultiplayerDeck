using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // IMGUI and the game's uGUI process mouse clicks independently. Transparent raycast
    // targets cover only the visible controls, leaving the rest of the game interactive.
    internal sealed class OverlayInputShield
    {
        private readonly RectTransform entry;
        private readonly Image backdrop;
        private readonly RectTransform panel;

        internal OverlayInputShield(Transform owner)
        {
            var root = new GameObject("Multiplayer UI input", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(owner, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            entry = MakeTarget(root.transform, "Room button");
            backdrop = entry.GetComponent<Image>();
            panel = MakeTarget(root.transform, "Open panel");
        }

        private static RectTransform MakeTarget(Transform parent, string name)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            obj.GetComponent<Image>().color = Color.clear;
            return rect;
        }

        internal void Place(Rect button, Rect content, bool dimBackground = false)
        {
            backdrop.color = dimBackground ? new Color(.02f, .04f, .08f, .54f) : Color.clear;
            SetRect(entry, button);
            SetRect(panel, content);
        }

        private static void SetRect(RectTransform target, Rect bounds)
        {
            target.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            target.sizeDelta = bounds.size;
        }
    }
}
