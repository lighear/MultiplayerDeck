using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // Keep native targeting and controller navigation alive while its local arrows are hidden.
    internal sealed class AllyTargetArrows
    {
        private readonly HashSet<TargetSelect> hidden = new HashSet<TargetSelect>();
        private readonly List<Graphic> graphics = new List<Graphic>();
        private readonly List<Renderer> renderers = new List<Renderer>();

        internal void Hide()
        {
            Hide(TargetSelects.OneSelect);
            if (TargetSelects.MultySelect != null)
                foreach (var arrow in TargetSelects.MultySelect) Hide(arrow);
        }

        private void Hide(TargetSelect arrow)
        {
            if (arrow == null || TargetSelects.ThisObject == null ||
                arrow.transform.parent != TargetSelects.ThisObject.transform || !hidden.Add(arrow)) return;
            foreach (var graphic in arrow.GetComponentsInChildren<Graphic>(true))
                if (graphic.enabled) { graphics.Add(graphic); graphic.enabled = false; }
            foreach (var renderer in arrow.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled) { renderers.Add(renderer); renderer.enabled = false; }
        }

        internal void Restore()
        {
            if (hidden.Count == 0) return;
            foreach (var graphic in graphics) if (graphic != null) graphic.enabled = true;
            foreach (var renderer in renderers) if (renderer != null) renderer.enabled = true;
            hidden.Clear(); graphics.Clear(); renderers.Clear();
        }
    }
}
