using System.Globalization;
using System.Linq;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private static readonly Color goldRim = new Color(1f, .78f, .32f);
        private ulong openTeam, wantedTeam;
        private AllyCastTarget[] displayedRows;
        private float aim, unfold, hoveredAt;
        private int animatedFrame = -1;
        private static Rect playerBounds, investigatorBounds;
        private static int pickerFrame = -1;

        [HarmonyLib.HarmonyPatch(typeof(BattleChar), nameof(BattleChar.Click))]
        private static class PreventLocalTargetClick
        {
            private static bool Prefix()
            {
                if (AllyCastSession.Locked) return false;
                var mouse = Input.mousePosition;
                var pos = new Vector2(mouse.x, Screen.height - mouse.y);
                return !AllyCastSession.Picking || Time.frameCount - pickerFrame > 1 ||
                    !(Input.GetMouseButtonDown(0) || Input.GetMouseButtonUp(0)) ||
                    !(playerBounds.Contains(pos) || investigatorBounds.Contains(pos));
            }
        }

        private Rect DrawBattleAvatars()
        {
            var bounds = BattleAvatarBounds(out float size, out float gap);
            if (bounds.width <= 0)
            {
                openTeam = wantedTeam = 0; displayedRows = null; aim = unfold = 0; investigatorBounds = Rect.zero;
                return Rect.zero;
            }
            bool picking = AllyCastSession.Picking;
            float now = Time.unscaledTime;
            var mouse = Event.current.mousePosition;
            var peers = ExchangeRecipientPicker.Teammates().ToArray();
            float bob = 4f * HudScale;
            playerBounds = Rect.MinMaxRect(bounds.xMin, bounds.yMin - bob, bounds.xMax, bounds.yMax + bob);
            ulong hovered = 0;
            for (int i = 0; i < peers.Length; i++)
            {
                var hit = new Rect(bounds.x + i * (size + gap), playerBounds.y, size, playerBounds.height);
                if (hit.Contains(mouse)) hovered = peers[i].steamUser.m_SteamID;
            }
            if (picking && hovered != 0) { wantedTeam = hovered; hoveredAt = now; }
            else if (picking && openTeam != 0 && investigatorBounds.width > 0 &&
                mouse.x >= investigatorBounds.xMin && mouse.x <= investigatorBounds.xMax &&
                mouse.y >= Mathf.Min(investigatorBounds.yMin, playerBounds.yMin) &&
                mouse.y <= Mathf.Max(investigatorBounds.yMax, playerBounds.yMax)) hoveredAt = now;
            else if (!picking || now - hoveredAt > .18f) wantedTeam = 0;

            if (animatedFrame != Time.frameCount)
            {
                float dt = Time.unscaledDeltaTime;
                aim = Mathf.MoveTowards(aim, picking ? 1f : 0f, dt * 6f);
                // Fade out the previous team before introducing the next team's portraits.
                if (unfold == 0 && openTeam != wantedTeam) { openTeam = wantedTeam; displayedRows = null; }
                var snapshot = AllyCastSession.Targets(openTeam);
                if (snapshot != null) displayedRows = snapshot;
                bool show = openTeam != 0 && openTeam == wantedTeam && snapshot?.Length > 0;
                unfold = Mathf.MoveTowards(unfold, show ? 1f : 0f, dt * (show ? 6f : 9f));
                animatedFrame = Time.frameCount;
            }
            pickerFrame = Time.frameCount;
            for (int i = 0; i < peers.Length; i++)
            {
                var peer = peers[i];
                ulong id = peer.steamUser.m_SteamID;
                float strength = Mathf.SmoothStep(0, 1, aim);
                var hit = new Rect(bounds.x + i * (size + gap), bounds.y + Mathf.Sin(now * 4.2f - i * .48f) * bob * strength, size, size);
                Fill(hit, Color.Lerp(edge, goldRim, strength), 4);
                float inset = 2 + strength * HudScale;
                var face = new Rect(hit.x + inset, hit.y + inset, size - inset * 2, size - inset * 2);
                Fill(face, surface, 3);
                if (peer.pixmap != null) GUI.DrawTexture(face, peer.pixmap, ScaleMode.ScaleToFit);
                else GUI.Label(face, string.IsNullOrEmpty(peer.userName) ? "?" : StringInfo.GetNextTextElement(peer.userName), avatarStyle);
                if (picking)
                {
                    if (hovered == id && ClickReleased() && AllyCastSession.GroupTarget)
                        SelectGroup(id);
                }
                else if (!AllyCastSession.Locked)
                {
                    if (hit.Contains(mouse)) GUI.Box(new Rect(Mathf.Min(hit.x, Screen.width - 190), hit.y - 25, 190, 24),
                        Loc.Format("MD_RemotePartyPanel_ViewTeam", peer.userName));
                    if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) selectedAvatar = peer;
                }
            }
            investigatorBounds = DrawInvestigators(bounds, size, gap, picking && openTeam == wantedTeam && !AllyCastSession.Locked);
            return playerBounds;
        }

        private static bool ClickReleased() => Event.current.type == EventType.MouseUp && Event.current.button == 0;

        private static void SelectGroup(ulong peer)
        {
            var representative = AllyCastSession.Targets(peer)?.FirstOrDefault(t => t.CasterSlot != -1);
            if (representative != null && AllyCastSession.Choose(peer, representative)) Event.current.Use();
        }

        private Rect DrawInvestigators(Rect rail, float size, float gap, bool interactive)
        {
            var rows = displayedRows;
            if (unfold <= 0 || rows == null || rows.Length == 0) return Rect.zero;
            float reveal = Mathf.SmoothStep(0, 1, unfold);
            float column = Mathf.Min(size * 1.8f + 2 * gap, (Screen.width - 2 * gap) / rows.Length);
            float width = rows.Length * column;
            float barHeight = 26f * HudScale;
            float height = barHeight + size + 3 * gap;
            float left = Mathf.Clamp(rail.xMax - width, gap, Screen.width - width - gap);
            float top = rail.yMin - height - gap * 2;
            if (top < gap) top = rail.yMax + gap * 2;
            var tray = new Rect(left, top + (1 - reveal) * (top < rail.y ? gap * 2 : -gap * 2), width, height);
            Fill(tray, new Color(ink.r, ink.g, ink.b, .94f * reveal), 5);
            Color tint = GUI.color;
            bool group = AllyCastSession.GroupTarget;
            bool canSelectGroup = group && rows.Any(r => r.CasterSlot != -1);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                var hit = new Rect(tray.x + i * column, tray.y, column, tray.height);
                var frame = new Rect(hit.x + gap + 2, tray.y + barHeight + 2 * gap + 2, column - 2 * gap - 4, size - 4);
                LoadPortrait(row.Key);
                portraits.TryGetValue(row.Key, out var portrait);
                var image = portrait?.Sprite == null ? frame : PortraitRect(frame, portrait.Sprite);
                var face = Rect.MinMaxRect(image.xMin - 2, image.yMin - 2, image.xMax + 2, image.yMax + 2);
                var bar = new Rect(hit.center.x - 4 * HudScale, tray.y + gap, 8 * HudScale, barHeight);
                bool over = hit.Contains(Event.current.mousePosition);
                bool legal = group ? canSelectGroup : row.CasterSlot != -1;
                GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * reveal * (legal ? 1f : .45f));
                Fill(face, over && legal ? goldRim : edge, 3);
                Fill(image, surface, 2);
                if (portrait?.Sprite != null) DrawSprite(image, portrait.Sprite);
                Fill(bar, edge, 2);
                bar = new Rect(bar.x + 1, bar.y + 1, bar.width - 2, bar.height - 2);
                Fill(bar, ink, 1);
                DrawVerticalHP(bar, row.Recovery, row.MaxHP, new Color(.38f, .66f, .38f));
                DrawVerticalHP(bar, row.HP, row.MaxHP, new Color(.80f, .23f, .28f));
                GUI.color = tint;
                if (!over || !interactive || reveal < .45f) continue;
                if (Event.current.type == EventType.Repaint)
                {
                    string name = string.IsNullOrEmpty(portrait?.Name) ? row.Name : portrait.Name;
                    string label = Loc.Format("MD_AllyCast_HP", name, row.HP, row.MaxHP);
                    float w = GUI.skin.box.CalcSize(new GUIContent(label)).x + 12;
                    var tip = tray.x >= w + gap ? new Rect(tray.x - w - gap, face.center.y - 12, w, 24) :
                        new Rect(Mathf.Clamp(face.center.x - w / 2, 0, Screen.width - w), top < rail.y ? Mathf.Max(0, tray.y - 25) : tray.yMax, w, 24);
                    GUI.Box(tip, label);
                }
                if (legal && ClickReleased())
                {
                    if (group) SelectGroup(openTeam);
                    else if (AllyCastSession.Choose(openTeam, row)) Event.current.Use();
                }
            }
            return tray;
        }

        private static void DrawVerticalHP(Rect bar, int amount, int max, Color color)
        {
            float fill = bar.height * Mathf.Clamp01(amount / (float)Mathf.Max(1, max));
            if (fill > 0) Fill(new Rect(bar.x, bar.yMax - fill, bar.width, fill), color, 1);
        }
    }
}
