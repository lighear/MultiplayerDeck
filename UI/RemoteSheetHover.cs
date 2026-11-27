using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // A dedicated raycast surface keeps native skill, inventory and portrait click
    // handlers out of read-only previews. Scroll events can still reach the parent.
    internal sealed class RemoteSheetHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Func<Transform, GameObject> open;
        private GameObject popup;
        private bool inside;

        internal static RemoteSheetHover Attach(Transform parent)
        {
            var target = new GameObject("Inspect details", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            var rect = (RectTransform)target.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.offsetMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMax = Vector2.zero;
            target.GetComponent<Image>().color = Color.clear;
            target.GetComponent<CanvasGroup>().ignoreParentGroups = true;
            return target.AddComponent<RemoteSheetHover>();
        }

        internal void Bind(Func<Transform, GameObject> show)
        {
            Close();
            open = show;
            if (inside) Show();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            inside = true;
            Show();
        }

        private void Show()
        {
            if (open == null || popup != null) return;
            ToolTipWindow.ToolTipDestroy();
            ToolTipWindow.TooltipParant = gameObject;
            popup = open(transform);
            if (popup == null) return;
            var group = popup.GetComponent<CanvasGroup>() ?? popup.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
        }

        public void OnPointerExit(PointerEventData e) => Leave();
        private void OnDisable() => Leave();

        private void Leave()
        {
            inside = false;
            Close();
        }

        private void Close()
        {
            // A skill can replace its own popup with a linked skill preview.
            if (ToolTipWindow.ToolTip != null && (ToolTipWindow.ToolTip == popup || ToolTipWindow.TooltipParant == gameObject))
                ToolTipWindow.ToolTipDestroy();
            popup = null;
        }
    }
}
