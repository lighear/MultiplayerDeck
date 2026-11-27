using System;
using System.Linq;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private static MultiplayerDeckMainUI inspector;
        private RemotePlayer inspected;
        private ILobby inspectedRoom;
        private string statusRequest;
        private int selectedMember;
        private float refreshPartyAt;
        private PartyMemberStatus[] partyStatus;
        private Rect partyRect;
        private Vector2 statusScroll;

        private static bool CanInspectMap => BattleSystem.instance == null && FieldSystem.instance != null &&
            TogetherManager.ActiveLobby != null;

        private void OpenParty(RemotePlayer player)
        {
            inspector = this;
            inspected = player;
            inspectedRoom = TogetherManager.ActiveLobby;
            statusRequest = Guid.NewGuid().ToString("N");
            selectedMember = 0;
            statusScroll = Vector2.zero;
            partyStatus = null;
            refreshPartyAt = 0;
            float w = Mathf.Min(490f, Screen.width), h = Mathf.Min(390f, Screen.height);
            partyRect = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            UpdatePartyInspection();
        }

        private void CloseParty()
        {
            if (inspector == this) inspector = null;
            inspected = null;
            inspectedRoom = null;
            partyStatus = null;
        }

        internal static void ReceivePartyStatus(RemotePlayer player, PartyStatusMessage message)
        {
            if (inspector != null && inspector.inspectedRoom == TogetherManager.ActiveLobby &&
                inspector.inspected?.IsUser(player.steamUser) == true && inspector.statusRequest == message.Request)
                inspector.partyStatus = message.Members;
        }

        private void UpdatePartyInspection()
        {
            if (inspected == null) return;
            if (!CanInspectMap || inspectedRoom != TogetherManager.ActiveLobby || !TogetherManager.players.Any(p => p.IsUser(inspected.steamUser)))
            { CloseParty(); return; }
            if (Time.unscaledTime < refreshPartyAt) return;
            refreshPartyAt = Time.unscaledTime + 1.5f;
            MessageDispatcher.Send(new PartyStatusMessage { Recipient = inspected.steamUser.m_SteamID, Request = statusRequest });
        }

        private void DrawMapPartyTarget(Rect voteArea)
        {
            var mouse = Event.current.mousePosition;
            if (!CanInspectMap || voteArea.Contains(mouse) || !TryFindMapPlayer(mouse, out var player, out var hit)) return;
            GUI.Box(new Rect(hit.center.x - 76f, Mathf.Max(0, hit.y - 27f), 152f, 26f), "查看 " + player.userName + " 的队伍");
            if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) OpenParty(player);
        }

        private static bool TryFindMapPlayer(Vector2 mouse, out RemotePlayer player, out Rect hit)
        {
            player = null;
            hit = default;
            if (!CanInspectMap || (UIManager.NowActiveUI != null && UIManager.NowActiveUI.isActiveAndEnabled)) return false;
            var camera = FieldSystem.instance.MainCamera;
            if (camera == null) return false;
            foreach (var p in TogetherManager.players)
            {
                if (p == null || p == TogetherManager.currentUser ||
                    !MultiLucySkelController.GetPlayerController(p.steamUser.m_SteamID, out var remote) || remote == null) continue;
                var renderer = remote.Spinedata?.GetComponent<Renderer>();
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                var bounds = renderer.bounds;
                var min = camera.WorldToScreenPoint(bounds.min);
                var max = camera.WorldToScreenPoint(bounds.max);
                if (min.z <= 0 || max.z <= 0) continue;
                hit = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Screen.height - Mathf.Max(min.y, max.y),
                    Mathf.Max(min.x, max.x), Screen.height - Mathf.Min(min.y, max.y));
                if (!hit.Contains(mouse)) continue;
                if (PointerOnControl(new Vector2(mouse.x, Screen.height - mouse.y))) return false;
                player = p;
                return true;
            }
            return false;
        }

        // Decorative HUD images can raycast over the entire field; only an interactive
        // control or an open game window should take priority over a map avatar.
        private static bool PointerOnControl(Vector2 screenPoint)
        {
            var system = EventSystem.current;
            if (system == null) return false;
            var hits = new System.Collections.Generic.List<RaycastResult>();
            system.RaycastAll(new PointerEventData(system) { position = screenPoint }, hits);
            return hits.Any(h => h.gameObject != null &&
                (h.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null ||
                 ExecuteEvents.GetEventHandler<IPointerClickHandler>(h.gameObject) != null));
        }

        private void DrawPartyWindow(int id)
        {
            if (GUI.Button(new Rect(partyRect.width - 64f, 3f, 54f, 22f), "关闭")) CloseParty();
            if (partyStatus == null || partyStatus.Length == 0)
                GUILayout.Label(partyStatus == null ? "正在读取队友状态…" : "队友尚未选择调查员。");
            else
            {
                selectedMember = Mathf.Clamp(selectedMember, 0, partyStatus.Length - 1);
                selectedMember = GUILayout.SelectionGrid(selectedMember, partyStatus.Select(p => p.Name).ToArray(), Mathf.Min(4,partyStatus.Length));
                var c = partyStatus[selectedMember];
                statusScroll = GUILayout.BeginScrollView(statusScroll);
                GUILayout.Label(c.Name + "    Lv." + c.Level + "    生命 " + c.Hp + "/" + c.MaxHp, subTitleStyle);
                GUILayout.Label($"攻击 {c.Attack:0.#}     治疗 {c.Healing:0.#}     防御 {c.Defense:0.#}%");
                GUILayout.Label($"命中 {c.Hit:0.#}%     闪避 {c.Dodge:0.#}%     暴击 {c.Critical:0.#}%");
                GUILayout.Label("装备    " + StatusList(c.Equipment));
                GUILayout.Label("固定技能    " + (string.IsNullOrEmpty(c.FixedSkill) ? "无" : c.FixedSkill));
                GUILayout.Label("已学技能    " + StatusList(c.Skills));
                GUILayout.Label("状态    " + StatusList(c.Buffs));
                GUILayout.EndScrollView();
            }
            GUI.DragWindow(new Rect(0, 0, partyRect.width - 72f, 26f));
        }

        private static string StatusList(string[] names) => names == null || names.Length == 0 ? "无" :
            string.Join("、", names.GroupBy(n => n).Select(g => g.Count() > 1 ? g.Key + " ×" + g.Count() : g.Key));
    }
}
