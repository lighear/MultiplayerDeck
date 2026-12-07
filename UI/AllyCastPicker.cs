using System.Globalization;
using System.Linq;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private static readonly Color goldRim = new Color(1f, .78f, .32f);
        private readonly AllyTargetArrows localTargetArrows = new AllyTargetArrows();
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
            bool picking = AllyCastSession.Picking;
            bool advance = animatedFrame != Time.frameCount;
            if (advance)
            {
                aim = Mathf.MoveTowards(aim, picking ? 1f : 0f, Time.unscaledDeltaTime * 5.5f);
                animatedFrame = Time.frameCount;
            }
            var bounds = BattleAvatarBounds(out float size, out float gap);
            if (bounds.width <= 0)
            {
                openTeam = wantedTeam = 0; displayedRows = null; aim = unfold = 0; investigatorBounds = Rect.zero;
                localTargetArrows.Restore();
                return Rect.zero;
            }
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
            if (hovered != 0) { wantedTeam = hovered; hoveredAt = now; }
            else if (wantedTeam != 0 && InPortraitFlyout(mouse)) hoveredAt = now;
            else if (now - hoveredAt > .065f) wantedTeam = 0;

            if (advance)
            {
                float dt = Time.unscaledDeltaTime;
                if (unfold == 0 && openTeam != wantedTeam) { openTeam = wantedTeam; displayedRows = null; }
                var snapshot = picking ? AllyCastSession.Targets(openTeam) : RoomPresence.HealthRows(openTeam);
                if (snapshot != null) displayedRows = snapshot;
                bool show = openTeam != 0 && openTeam == wantedTeam && snapshot?.Length > 0;
                float duration = show ? .30f : wantedTeam == 0 ? .22f : .14f;
                unfold = Mathf.MoveTowards(unfold, show ? 1f : 0f, dt / duration);
            }
            pickerFrame = Time.frameCount;
            if (picking && wantedTeam != 0) localTargetArrows.Hide();
            else localTargetArrows.Restore();
            var strength = Mathf.SmoothStep(0, 1, aim);
            Rect Avatar(int index) => new Rect(bounds.x + index * (size + gap),
                bounds.y + (picking && peers[index].steamUser.m_SteamID == wantedTeam ? 0f :
                    Mathf.Sin(now * 4.2f - index * .48f) * bob * strength), size, size);
            int origin = System.Array.FindIndex(peers, p => p.steamUser.m_SteamID == openTeam);
            investigatorBounds = origin < 0 ? Rect.zero : DrawInvestigators(bounds, Avatar(origin), picking &&
                openTeam == wantedTeam && !AllyCastSession.Locked);
            for (int i = 0; i < peers.Length; i++)
            {
                var peer = peers[i];
                ulong id = peer.steamUser.m_SteamID;
                var hit = Avatar(i);
                bool focused = picking && wantedTeam == id;
                Fill(hit, focused ? goldRim : edge, 4);
                float inset = focused ? 2 + HudScale : 2;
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
            return playerBounds;
        }

        private static bool ClickReleased() => Event.current.type == EventType.MouseUp && Event.current.button == 0;

        private static bool InPortraitFlyout(Vector2 mouse)
        {
            if (investigatorBounds.width <= 0) return false;
            // Include the narrow passage from the player avatars to the investigator row.
            var area = investigatorBounds;
            if (area.yMax <= playerBounds.yMin) area.yMax = playerBounds.yMin;
            else if (area.yMin >= playerBounds.yMax) area.yMin = playerBounds.yMax;
            return area.Contains(mouse);
        }

        private static void SelectGroup(ulong peer)
        {
            var representative = AllyCastSession.Targets(peer)?.FirstOrDefault(t => t.CasterSlot != -1);
            if (representative != null && AllyCastSession.Choose(peer, representative)) Event.current.Use();
        }

        private Rect DrawInvestigators(Rect rail, Rect avatar, bool interactive)
        {
            var rows = displayedRows;
            if (unfold <= 0 || rows == null || rows.Length == 0) return Rect.zero;
            float scale = HudScale, gap = 4 * scale;
            float faceHeight = 30 * scale, barHeight = 39 * scale;
            float column = Mathf.Min(58 * scale, (rail.xMax - gap) / rows.Length);
            float width = rows.Length * column;
            float height = barHeight + faceHeight + 3 * gap;
            // Align the visible portrait border, not the extra hit area around the last column.
            var frame = new Rect(gap, barHeight + 2 * gap, column - 2 * gap, faceHeight);
            Rect last = InvestigatorImage(rows[rows.Length - 1].Key, frame, out _);
            float left = rail.xMax - (rows.Length - 1) * column - last.xMax - 2;
            float top = rail.yMin - height - gap * 2;
            if (top < gap) top = rail.yMax + gap * 2;
            var tray = new Rect(left, top, width, height);
            float liquid = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.63f, 1f, unfold));
            Color tint = GUI.color;
            bool group = AllyCastSession.GroupTarget;
            bool canSelectGroup = group && rows.Any(r => r.CasterSlot != -1);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                var hit = new Rect(tray.x + i * column, tray.y, column, tray.height);
                var image = InvestigatorImage(row.Key, frame, out var portrait);
                image.position += hit.position;
                float stagger = rows.Length > 1 ? .075f * i / (rows.Length - 1) : 0f;
                float flight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(stagger, .55f + stagger, unfold));
                if (flight <= 0) continue;
                var center = Vector2.Lerp(avatar.center, image.center, flight);
                float arc = 4 * flight * (1 - flight);
                center.y += (top < rail.y ? -1 : 1) * arc * 19 * scale;
                center.x += arc * (i - (rows.Length - 1) * .5f) * 4 * scale;
                image.size *= Mathf.Lerp(.25f, 1f, flight);
                image.center = center;
                var face = Rect.MinMaxRect(image.xMin - 2, image.yMin - 2, image.xMax + 2, image.yMax + 2);
                bool over = hit.Contains(Event.current.mousePosition);
                bool legal = !AllyCastSession.Picking || (group ? canSelectGroup : row.CasterSlot != -1);
                GUI.color = new Color(tint.r, tint.g, tint.b, tint.a * flight * (legal ? 1f : .45f));
                Fill(face, over && legal && interactive ? goldRim : edge, 3);
                Fill(image, surface, 2);
                if (portrait?.Sprite != null) DrawSprite(image, portrait.Sprite);
                if (liquid > 0) DrawInvestigatorHealth(hit.center.x, tray.y + gap + barHeight, barHeight * liquid, row, scale);
                GUI.color = tint;
                if (!over || flight < .92f) continue;
                if (Event.current.type == EventType.Repaint)
                {
                    string name = string.IsNullOrEmpty(portrait?.Name) ? row.Name : portrait.Name;
                    string label = Loc.Format("MD_AllyCast_HP", name, row.HP, row.MaxHP);
                    float w = GUI.skin.box.CalcSize(new GUIContent(label)).x + 12;
                    var tip = tray.x >= w + gap ? new Rect(tray.x - w - gap, face.center.y - 12, w, 24) :
                        new Rect(Mathf.Clamp(face.center.x - w / 2, 0, Screen.width - w), top < rail.y ? Mathf.Max(0, tray.y - 25) : tray.yMax, w, 24);
                    GUI.Box(tip, label);
                }
                if (interactive && legal && ClickReleased())
                {
                    if (group) SelectGroup(openTeam);
                    else if (AllyCastSession.Choose(openTeam, row)) Event.current.Use();
                }
            }
            return tray;
        }

        private Rect InvestigatorImage(string key, Rect frame, out CardPortrait portrait)
        {
            LoadPortrait(key);
            portraits.TryGetValue(key, out portrait);
            return portrait?.Sprite == null ? frame : PortraitRect(frame, portrait.Sprite);
        }

        private static void DrawInvestigatorHealth(float x, float bottom, float height, AllyCastTarget row, float scale)
        {
            var rim = new Rect(x - 6 * scale, bottom - height, 12 * scale, height);
            Fill(rim, new Color(.69f, .61f, .44f, .94f), 2 * scale);
            float inset = 1.2f * scale;
            if (height <= 2 * inset) return;
            var bar = new Rect(rim.x + inset, rim.y + inset, rim.width - 2 * inset, height - 2 * inset);
            Fill(bar, new Color(.14f, .10f, .13f), scale);
            DrawVerticalHP(bar, row.Recovery, row.MaxHP, new Color(.41f, .64f, .39f));
            DrawVerticalHP(bar, row.HP, row.MaxHP, new Color(.80f, .23f, .30f));
            float filled = bar.height * Mathf.Clamp01(row.HP / (float)Mathf.Max(1, row.MaxHP));
            if (filled > scale) Fill(new Rect(bar.x, bar.yMax - filled, bar.width, scale), new Color(1f, .62f, .59f), 0);
            Fill(new Rect(bar.x, bar.y, scale, bar.height), new Color(1f, .93f, .82f, .18f), 0);
            if (height > 12 * scale)
                for (int tick = 1; tick <= 3; tick++)
                    Fill(new Rect(bar.xMax - 2 * scale, bar.y + tick * bar.height / 4, 2 * scale, scale), new Color(.18f, .11f, .13f, .6f), 0);
        }

        private static void DrawVerticalHP(Rect bar, int amount, int max, Color color)
        {
            float fill = bar.height * Mathf.Clamp01(amount / (float)Mathf.Max(1, max));
            if (fill > 0) Fill(new Rect(bar.x, bar.yMax - fill, bar.width, fill), color, 1);
        }
    }
}
