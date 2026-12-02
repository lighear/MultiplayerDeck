using System;
using System.Linq;
using System.Collections.Generic;
using GameDataEditor;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private static MultiplayerDeckMainUI inspector;
        private RemotePlayer inspected, selectedAvatar;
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

        private sealed class CardPortrait
        {
            public Sprite Sprite;
            public Vector2 Size, Pivot;
        }
        private readonly Dictionary<string, CardPortrait> portraits = new Dictionary<string, CardPortrait>();

        private void LoadPortrait(string key, string skinKey)
        {
            if (string.IsNullOrEmpty(key) || portraits.ContainsKey(key)) return;
            var portrait = new CardPortrait();
            portraits.Add(key, portrait);
            var skin = string.IsNullOrEmpty(skinKey) ? null : new GDECharacter_SkinData(skinKey);
            var data = key == "Lucy" ? null : new GDECharacterData(key);
            string path = skin?.Face_SmallButton_Path;
            if (string.IsNullOrEmpty(path)) path = data?.Face_SmallButton_Path;
            if (key == "Lucy" && string.IsNullOrEmpty(path)) path = "Image/Character/SkillButton/Small/58 Lucy_Default";
            var life = AddressableLoadManager.ManageType.Battle;
            if (!string.IsNullOrEmpty(path))
            {
                AddressableLoadManager.LoadManagedAsset<Sprite>(path, life).Completed += op => portrait.Sprite = op.Result;
                return;
            }
            path = skin?.FaceSmallChar_Path;
            if (string.IsNullOrEmpty(path)) path = data?.FaceSmallChar_Path;
            float scale = .7f;
            if (string.IsNullOrEmpty(path))
            {
                path = string.IsNullOrEmpty(skin?.FaceOriginChar_Path) ? data?.FaceOriginChar_Path : skin.FaceOriginChar_Path;
                scale = .3f;
            }
            if (string.IsNullOrEmpty(path)) return;
            AddressableLoadManager.LoadManagedAsset<GameObject>(path, life).Completed += op =>
            {
                var image = op.Result == null ? null : op.Result.GetComponent<UnityEngine.UI.Image>();
                if (image == null) return;
                portrait.Sprite = image.sprite;
                portrait.Size = image.rectTransform.rect.size * scale;
                portrait.Pivot = image.rectTransform.pivot;
            };
        }

        private void DrawOwner(Rect face, string key)
        {
            if (Event.current.type != EventType.Repaint || key == null || !portraits.TryGetValue(key, out var portrait) ||
                portrait.Sprite == null) return;
            if (portrait.Size.y <= 0) { DrawSprite(face, portrait.Sprite); return; }
            GUI.BeginGroup(face);
            var size = portrait.Size * (face.height / 42f);
            DrawSprite(new Rect(face.width / 2 - size.x * portrait.Pivot.x,
                face.height / 2 - size.y * (1 - portrait.Pivot.y), size.x, size.y), portrait.Sprite);
            GUI.EndGroup();
        }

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
            portraits.Clear();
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
            foreach (var member in message.Status.Members)
                ui.LoadPortrait(member.Key, member.Skin);
            ui.LoadPortrait("Lucy", message.Status.LucySkin);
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
            float width = Mathf.Min(424f, Screen.width);
            float height = Mathf.Min(Screen.height - 8, battleParty == null ? 133 : 141 + 33 * battleParty.Members.Length + 42 * Mathf.Min(7, battleParty.Hand));
            var bounds = new Rect((Screen.width - width) / 2f, (Screen.height - height) / 2f, width, height);
            if (Event.current.type == EventType.Repaint) shield?.Place(new Rect(), bounds);
            GUILayout.Window(129453, bounds, DrawBattlePartyWindow, GUIContent.none, windowStyle);
        }

        private void DrawBattlePartyWindow(int id)
        {
            var heading = GUILayoutUtility.GetRect(1, 54, GUILayout.ExpandWidth(true));
            var avatar = new Rect(heading.x, heading.y + 1, 41, 41);
            Fill(avatar, new Color32(77, 66, 56, 255), 5);
            if (inspected.pixmap != null) GUI.DrawTexture(avatar, inspected.pixmap, ScaleMode.ScaleToFit);
            else GUI.Label(avatar, string.IsNullOrEmpty(inspected.userName) ? "?" : System.Globalization.StringInfo.GetNextTextElement(inspected.userName), avatarStyle);
            GUI.Label(new Rect(heading.x + 51, heading.y - 3, heading.width - 120, 28), inspected.userName, headerStyle);
            if (battleParty != null)
                GUI.Label(new Rect(heading.x + 52, heading.y + 25, heading.width - 123, 19), "法力 " + battleParty.Mana, mutedStyle);
            bool close = GUI.Button(new Rect(heading.xMax - 66, heading.y + 5, 64, 27), "返回  F", smallButton);
            Fill(new Rect(heading.x, heading.yMax - 5, heading.width, 1), new Color32(145, 122, 85, 255), 0);
            if (battleParty == null || Time.unscaledTime - receivedAt > 5f)
                GUILayout.Label("等待队友的战斗状态…", mutedStyle);
            else
            {
                battleScroll = GUILayout.BeginScrollView(battleScroll);
                var ally = BattleSystem.instance.AllyTeam.Chars.OfType<BattleAlly>().FirstOrDefault(a => a != null);
                foreach (var member in battleParty.Members)
                {
                    var rect = GUILayoutUtility.GetRect(1, 33, GUILayout.ExpandWidth(true));
                    DrawOwner(new Rect(rect.x, rect.y + 2, 38, 27), member.Key);
                    GUI.Label(new Rect(rect.x + 44, rect.y, 96, 28), member.Name + (member.Dead ? " · 倒下" : ""), playerNameStyle);
                    var hp = new Rect(rect.x + 144, rect.y + 6, Mathf.Max(1, rect.width - 146), 17);
                    Fill(hp, Color.black, 2);
                    float max = Mathf.Max(1, Mathf.Max(member.MaxHp, member.Hp));
                    DrawHealthSegment(hp, member.Recovery / max, ally?.HPMin?.sprite, new Color32(79, 165, 73, 255));
                    DrawHealthSegment(hp, member.Hp / max, ally?.UI.HP_Image?.sprite, new Color32(176, 37, 39, 255));
                    GUI.Label(hp, $"  {member.Hp} / {member.MaxHp}", playerNameStyle);
                }
                Divider();
                GUILayout.Label("手牌   " + battleParty.Hand, subTitleStyle);
                var template = BattleSystem.instance.ActWindow.Window.SkillButton.GetComponentInChildren<SkillButton>(true);
                foreach (var card in battleParty.Cards ?? Array.Empty<BattlePartyStatus.HandCard>())
                {
                    var slot = GUILayoutUtility.GetRect(1, 42, GUILayout.ExpandWidth(true));
                    var row = new Rect(slot.x, slot.y + 2, slot.width, 39);
                    DrawSprite(row, template.Window.sprite);
                    if (card.Key != null && handArt.TryGetValue(card.Key, out var art))
                        DrawSprite(new Rect(row.xMax - row.width * .52f, row.y + 3, row.width * .48f, row.height - 6), art, true);
                    DrawOwner(new Rect(row.x + 2, row.y + 3, 46, 33), card.Owner);
                    DrawSprite(new Rect(row.x + 45, row.y + 3, 9, 33), template.FaceLine.sprite);
                    GUI.Label(new Rect(row.x + 58, row.y, row.width - 104, row.height), card.Name, playerNameStyle);
                    var crystal = new Rect(row.xMax - 41, row.y, 39, 39);
                    DrawSprite(crystal, template.OriginMP);
                    GUI.Label(crystal, card.Cost.ToString(), manaStyle);
                }
                GUILayout.EndScrollView();
            }
            if (close) CloseParty();
        }

        private static void DrawHealthSegment(Rect bar, float fraction, Sprite sprite, Color color)
        {
            if (Event.current.type != EventType.Repaint || fraction <= 0) return;
            var clip = new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(fraction), bar.height);
            if (sprite == null) { Fill(clip, color, 1); return; }
            GUI.BeginGroup(clip);
            DrawSprite(new Rect(0, 0, bar.width, bar.height), sprite);
            GUI.EndGroup();
        }

        private static void DrawSprite(Rect rect, Sprite sprite, bool crop = false)
        {
            if (sprite == null || Event.current.type != EventType.Repaint) return;
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            var tex = sprite.texture;
            float width = uv.z - uv.x, height = uv.w - uv.y;
            float shown = crop ? Mathf.Min(height, width * tex.width * rect.height / (rect.width * tex.height)) : height;
            GUI.DrawTextureWithTexCoords(rect, tex, new Rect(uv.x, uv.y + (height - shown) / 2, width, shown));
        }

        private Rect DrawBattleAvatars()
        {
            if (BattlePartyStatusMessage.CurrentBattle == null) return Rect.zero;
            var lucy = BattleSystem.instance.LucyFace;
            var rect = lucy == null ? null : lucy.transform as RectTransform;
            var canvas = rect == null ? null : rect.GetComponentInParent<Canvas>();
            float size = Mathf.Clamp(Screen.height * .057f, 32, 58);
            float top = canvas == null ? Screen.height * .78f : BoundsOnScreen(rect, canvas).yMin;
            float y = Mathf.Clamp(top - size - 6, Screen.height * .55f, Screen.height * .78f - size);
            float x = 8;
            foreach (var peer in TogetherManager.players)
            {
                if (peer == null || peer.IsUser(TogetherManager.currentUser.steamUser)) continue;
                var hit = new Rect(x, y, size, size);
                Fill(hit, edge, 4);
                var face = new Rect(x + 2, y + 2, size - 4, size - 4);
                if (peer.pixmap != null) GUI.DrawTexture(face, peer.pixmap, ScaleMode.ScaleToFit);
                else
                {
                    Fill(face, surface, 3);
                    GUI.Label(face, string.IsNullOrEmpty(peer.userName) ? "?" : System.Globalization.StringInfo.GetNextTextElement(peer.userName), avatarStyle);
                }
                if (hit.Contains(Event.current.mousePosition))
                    GUI.Box(new Rect(x, y - 25, Mathf.Min(190, Screen.width - x), 24), "查看 " + peer.userName + " 的队伍");
                if (GUI.Button(hit, GUIContent.none, GUIStyle.none)) selectedAvatar = peer;
                x += size + 4;
            }
            return x > 8 ? new Rect(8, y, x - 12, size) : Rect.zero;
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
