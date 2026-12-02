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
        private float refreshPartyAt;
        private PartyMemberStatus[] partyStatus;
        private RemoteCharacterSheet partySheet;
        private string revision;
        private string inspectedBattle;
        private BattlePartyStatus battleParty;
        private int poll, received;
        private float receivedAt;
        private Vector2 battleScroll;

        private static bool CanInspectMap => BattleSystem.instance == null && FieldSystem.instance != null &&
            TogetherManager.ActiveLobby != null;

        private void OpenParty(RemotePlayer player)
        {
            inspector = this;
            inspected = player;
            inspectedRoom = TogetherManager.ActiveLobby;
            statusRequest = Guid.NewGuid().ToString("N");
            partyStatus = null;
            revision = null;
            refreshPartyAt = 0;
            inspectedBattle = BattlePartyStatusMessage.CurrentBattle;
            if (inspectedBattle == null) partySheet = RemoteCharacterSheet.Open(player.userName);
            poll = received = 0;
            battleScroll = Vector2.zero;
            UpdatePartyInspection();
        }

        private void CloseParty()
        {
            if (inspector == this) inspector = null;
            if (partySheet != null) partySheet.Dismiss();
            partySheet = null;
            inspected = null;
            inspectedRoom = null;
            partyStatus = null;
            inspectedBattle = null;
            battleParty = null;
        }

        internal static void ReceivePartyStatus(RemotePlayer player, PartyStatusMessage message)
        {
            if (inspector != null && inspector.inspectedRoom == TogetherManager.ActiveLobby &&
                inspector.inspected?.IsUser(player.steamUser) == true && inspector.statusRequest == message.Request)
            {
                if (inspector.partySheet == null || inspector.revision == message.Revision) return;
                inspector.partySheet.Bind(message.Lucy, message.Members);
                inspector.partyStatus = message.Members;
                inspector.revision = message.Revision;
            }
        }

        private void UpdatePartyInspection()
        {
            if (inspected == null) return;
            bool valid = inspectedBattle != null ? inspectedBattle == BattlePartyStatusMessage.CurrentBattle :
                partySheet != null && !partySheet.Destoryed && CanInspectMap;
            if (!valid || inspectedRoom != TogetherManager.ActiveLobby || !TogetherManager.players.Any(p => p.IsUser(inspected.steamUser)))
            { CloseParty(); return; }
            if (Time.unscaledTime < refreshPartyAt) return;
            refreshPartyAt = Time.unscaledTime + 1.5f;
            if (inspectedBattle != null)
                MessageDispatcher.Send(new BattlePartyStatusMessage { Recipient = inspected.steamUser.m_SteamID,
                    Battle = inspectedBattle, Request = statusRequest, Sequence = ++poll });
            else MessageDispatcher.Send(new PartyStatusMessage { Recipient = inspected.steamUser.m_SteamID, Request = statusRequest });
        }

        internal static void ReceiveBattleParty(RemotePlayer sender, BattlePartyStatusMessage message)
        {
            var ui = inspector;
            if (ui == null || ui.inspectedRoom != TogetherManager.ActiveLobby || ui.inspected?.IsUser(sender.steamUser) != true ||
                ui.inspectedBattle != message.Battle || ui.statusRequest != message.Request || message.Sequence <= ui.received) return;
            ui.received = message.Sequence;
            ui.receivedAt = Time.unscaledTime;
            ui.battleParty = message.Status;
        }

        private void DrawBattleParty()
        {
            float width = Mathf.Min(440f, Screen.width), height = Mathf.Min(360f, Screen.height);
            var bounds = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), bounds);
            GUILayout.Window(129453, bounds, DrawBattlePartyWindow, GUIContent.none, windowStyle);
        }

        private void DrawBattlePartyWindow(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(inspected.userName + " 的队伍", headerStyle);
            GUILayout.FlexibleSpace();
            bool close = GUILayout.Button("返回  F", smallButton, GUILayout.Width(72f));
            GUILayout.EndHorizontal();
            if (battleParty == null || Time.unscaledTime - receivedAt > 5f)
                GUILayout.Label("等待队友的战斗状态…", mutedStyle);
            else
            {
                GUILayout.Label($"法力 {battleParty.Mana}     手牌 {battleParty.Hand}     队伍护盾 {battleParty.Barrier}", subTitleStyle);
                battleScroll = GUILayout.BeginScrollView(battleScroll);
                foreach (var member in battleParty.Members)
                {
                    Divider();
                    GUILayout.Label(member.Name + (member.Dead ? "（已倒下）" : ""), subTitleStyle);
                    GUILayout.Label($"生命 {member.Hp}/{member.MaxHp}     恢复极限 {member.Recovery}     护盾 {member.Barrier}", playerNameStyle);
                    foreach (var buff in member.Buffs) GUILayout.Label(buff, mutedStyle);
                }
                GUILayout.EndScrollView();
            }
            if (close) CloseParty();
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

    }
}
