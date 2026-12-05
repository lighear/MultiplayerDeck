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
        private readonly RectTransform targets;
        private readonly Button dismiss;

        internal OverlayInputShield(Transform owner, UnityEngine.Events.UnityAction closeParty)
        {
            var root = new GameObject("Multiplayer UI input", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            root.transform.SetParent(owner, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            entry = MakeTarget(root.transform, "Room button");
            backdrop = entry.GetComponent<Image>();
            dismiss = entry.gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(closeParty);
            dismiss.enabled = false;
            panel = MakeTarget(root.transform, "Open panel");
            targets = MakeTarget(root.transform, "Investigator portraits");
            SetRect(targets, Rect.zero);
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

        internal void Place(Rect button, Rect content, bool dimBackground = false, bool dismissOnClick = false, Rect flyout = default)
        {
            dismiss.enabled = dismissOnClick;
            backdrop.color = dimBackground ? new Color(.02f, .04f, .08f, .54f) : Color.clear;
            SetRect(entry, button);
            SetRect(panel, content);
            SetRect(targets, flyout);
        }

        private static void SetRect(RectTransform target, Rect bounds)
        {
            target.anchoredPosition = new Vector2(bounds.x, -bounds.y);
            target.sizeDelta = bounds.size;
        }
    }
}
