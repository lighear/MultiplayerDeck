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
        private readonly System.Collections.Generic.Dictionary<string, Sprite> handArt = new System.Collections.Generic.Dictionary<string, Sprite>();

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
            handArt.Clear();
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
            foreach (var card in message.Status.Cards ?? Array.Empty<BattlePartyStatus.HandCard>())
            {
                if (string.IsNullOrEmpty(card.Key) || ui.handArt.ContainsKey(card.Key)) continue;
                string key = card.Key, request = ui.statusRequest;
                ui.handArt[key] = null;
                var data = new GameDataEditor.GDESkillData(key);
                string path = string.IsNullOrEmpty(data.Image_1_Path) ? data.Image_0_Path : data.Image_1_Path;
                if (!string.IsNullOrEmpty(path))
                    AddressableLoadManager.LoadManagedAsset<Sprite>(path, AddressableLoadManager.ManageType.Battle).Completed +=
                        op => { if (ui != null && ui.inspected != null && ui.statusRequest == request) ui.handArt[key] = op.Result; };
            }
        }

        private void DrawBattleParty()
        {
            float width = Mathf.Min(572f, Screen.width), height = Mathf.Min(510f, Screen.height);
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
                    var rect = GUILayoutUtility.GetRect(1, 42, GUILayout.ExpandWidth(true));
                    GUI.Label(new Rect(rect.x, rect.y + 2, 118, 30), member.Name + (member.Dead ? " · 倒下" : ""), playerNameStyle);
                    var hp = new Rect(rect.x + 124, rect.y + 6, Mathf.Max(30, rect.width - 226), 20);
                    Fill(hp, surface, 3);
                    float ratio = member.MaxHp > 0 ? 1f / member.MaxHp : 0;
                    Fill(new Rect(hp.x, hp.y, hp.width * Mathf.Clamp01(member.Recovery * ratio), hp.height), new Color(.43f,.35f,.23f), 2);
                    Fill(new Rect(hp.x, hp.y, hp.width * Mathf.Clamp01(member.Hp * ratio), hp.height), new Color(.21f,.46f,.35f), 2);
                    GUI.Label(hp, $"  {member.Hp} / {member.MaxHp}", playerNameStyle);
                    GUI.Label(new Rect(hp.x, hp.yMax, hp.width, 18), "恢复极限 " + member.Recovery, mutedStyle);
                    GUI.Label(new Rect(hp.xMax + 8, hp.y, 88, 24), "护盾 " + member.Barrier, mutedStyle);
                }
                Divider();
                GUILayout.Label("当前手牌", subTitleStyle);
                var cards = battleParty.Cards ?? Array.Empty<BattlePartyStatus.HandCard>();
                for (int i = 0; i < cards.Length; i += 3)
                {
                    var line = GUILayoutUtility.GetRect(1, 95, GUILayout.ExpandWidth(true));
                    float width = line.width / 3;
                    for (int j = 0; j < 3 && i + j < cards.Length; j++)
                    {
                        var card = cards[i + j];
                        var box = new Rect(line.x + j * width, line.y + 2, width - 4, 89);
                        Fill(box, surface, 3);
                        if (card.Key != null && handArt.TryGetValue(card.Key, out var sprite) && sprite != null && Event.current.type == EventType.Repaint)
                        {
                            var tex = sprite.texture;
                            var uv = sprite.rect;
                            float crop = Mathf.Min(uv.height, uv.width * 43 / box.width);
                            GUI.DrawTextureWithTexCoords(new Rect(box.x, box.y, box.width, 43), tex,
                                new Rect(uv.x / tex.width, (uv.center.y - crop / 2) / tex.height, uv.width / tex.width, crop / tex.height));
                        }
                        GUI.Label(new Rect(box.x + 5, box.y + 44, box.width - 9, 22), card.Name, playerNameStyle);
                        GUI.Label(new Rect(box.x + 5, box.y + 65, box.width - 9, 21), $"{card.Cost} 费   {card.Owner}", mutedStyle);
                    }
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
