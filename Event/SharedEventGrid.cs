using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // Shared slots are projections of the host's inventory. They never enter the vanilla drag
    // payload: only an accepted receipt may create a real inventory item at the destination.
    internal sealed class SharedEventGrid
    {
        private readonly NetworkEventPanel panel;
        private readonly RectTransform rect;
        private readonly GridLayoutGroup layout;
        private readonly LayoutElement space;
        internal bool Dragging;

        internal SharedEventGrid(NetworkEventPanel panel)
        {
            this.panel = panel;
            var inv = panel.MyInven;
            inv.SlotClear();
            inv.ItemView = true;
            inv.NoSlot = false;
            var controls = panel.MyUI.gameObject.AddComponent<EventGridController>();
            controls.Panel = panel;
            inv.UseScript = controls;
            var frame = inv.Align;
            space = frame.GetComponent<LayoutElement>() ?? frame.AddComponent<LayoutElement>();
            var grid = new GameObject("Shared event slots", typeof(RectTransform), typeof(LayoutElement), typeof(GridLayoutGroup));
            grid.GetComponent<LayoutElement>().ignoreLayout = true;
            rect = (RectTransform)grid.transform;
            rect.SetParent(frame.transform, false);
            layout = grid.GetComponent<GridLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            inv.Align = grid;
        }

        internal void Show(List<ItemBase> items, int columns, string[] names = null)
        {
            int rows = (items.Count + columns - 1) / columns;
            layout.constraintCount = columns;
            layout.cellSize = new Vector2(60, 60);
            layout.spacing = new Vector2(names == null ? 4 : 35, names == null ? 4 : 38);
            layout.padding = new RectOffset(0, 0, names == null ? 0 : 32, 0);
            float height = rows * 60 + (rows - 1) * layout.spacing.y + layout.padding.top;
            rect.sizeDelta = new Vector2(columns * 60 + (columns - 1) * layout.spacing.x, height);
            // Anchor the first row on the vanilla item strip, with additional rows below it.
            rect.anchoredPosition = new Vector2(0, -(rows - 1) * (60 + layout.spacing.y) / 2f);
            space.minHeight = space.preferredHeight = height;
            panel.MyInven.CreateInven(items);
            for (int i = 0; i < items.Count; i++)
            {
                var slot = rect.GetChild(i).GetComponent<ItemSlot>();
                var drop = slot.gameObject.AddComponent<EventDropTarget>();
                drop.Panel = panel;
                drop.Index = i;
                if (names != null) AddLabel(slot.transform, names[i]);
                var item = slot.GetItem();
                if (item == null) continue;
                var drag = item.gameObject.AddComponent<EventGridDrag>();
                drag.Grid = this;
                drag.Panel = panel;
                drag.Index = i;
            }
        }

        private void AddLabel(Transform slot, string name)
        {
            var go = new GameObject("Player name", typeof(RectTransform), typeof(TextMeshProUGUI));
            var r = (RectTransform)go.transform;
            r.SetParent(slot, false);
            r.anchorMin = r.anchorMax = new Vector2(.5f, 1);
            r.pivot = new Vector2(.5f, 0);
            r.sizeDelta = new Vector2(94, 31);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = panel.MyUI.Desc_Inven.font;
            text.fontSharedMaterial = panel.MyUI.Desc_Inven.fontSharedMaterial;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 12;
            text.fontSizeMax = 19;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.richText = false;
            text.raycastTarget = false;
            text.text = name;
        }
    }

    internal sealed class EventGridController : MonoBehaviour, ITEM_USE
    {
        internal NetworkEventPanel Panel;
        public void ItemUse(ItemObject select)
        {
            if (GamepadManager.IsPad && !NetworkEventSession.Pending) Panel.QuickMove(select.Item);
        }
    }

    internal sealed class EventDropTarget : MonoBehaviour, IDropHandler
    {
        internal NetworkEventPanel Panel;
        internal int Index;
        public void OnDrop(PointerEventData e)
        {
            var drag = ItemObject.itemBeingDragged;
            if (!NetworkEventSession.Pending && drag?.DragItemData?.Item != null) Panel.Put(Index, drag);
        }
    }

    internal sealed class EventGridDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal SharedEventGrid Grid;
        internal NetworkEventPanel Panel;
        internal int Index;
        private string key;
        private RectTransform ghost;
        private Canvas canvas;

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || NetworkEventSession.Pending) return;
            key = Panel.DragKey(Index);
            if (key == null) return;
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            var obj = new GameObject("Dragged event item", typeof(RectTransform), typeof(Image));
            ghost = (RectTransform)obj.transform;
            ghost.SetParent(canvas.transform, false);
            ghost.sizeDelta = new Vector2(60, 60);
            var icon = obj.GetComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            icon.sprite = GetComponent<ItemObject>().Item.GetSprite;
            Grid.Dragging = true;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (ghost != null && RectTransformUtility.ScreenPointToWorldPointInRectangle((RectTransform)canvas.transform,
                e.position, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var point))
                ghost.position = point;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (ghost == null) return;
            var target = e.pointerCurrentRaycast.gameObject?.GetComponentInParent<ItemSlot>();
            string token = key;
            Clear();
            if (target != null && target.MyManager == PartyInventory.InvenM && !NetworkEventSession.Pending)
                Panel.Take(Index, token, target.Number);
        }

        private void OnDisable() => Clear();
        private void Clear()
        {
            if (ghost == null) return;
            Destroy(ghost.gameObject);
            ghost = null;
            Grid.Dragging = false;
        }
    }
}
