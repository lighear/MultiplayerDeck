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
            public string Name;
        }
        private readonly Dictionary<string, CardPortrait> portraits = new Dictionary<string, CardPortrait>();

        private void LoadPortrait(string key)
        {
            if (string.IsNullOrEmpty(key) || portraits.ContainsKey(key)) return;
            var portrait = new CardPortrait();
            portraits.Add(key, portrait);
            var data = key == "Lucy" ? null : new GDECharacterData(key);
            portrait.Name = data?.name;
            string path = key == "Lucy" ? "Image/Character/SkillButton/Small/58 Lucy_Default" : data.Face_SmallButton_Path;
            var life = AddressableLoadManager.ManageType.Battle;
            if (!string.IsNullOrEmpty(path))
            {
                AddressableLoadManager.LoadManagedAsset<Sprite>(path, life).Completed += op => portrait.Sprite = op.Result;
                return;
            }
            path = data?.FaceSmallChar_Path;
            float scale = .7f;
            if (string.IsNullOrEmpty(path))
            {
                path = data?.FaceOriginChar_Path;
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

        private static Rect PortraitRect(Rect frame, Sprite sprite)
        {
            // The portrait may occupy only part of an atlas. Fit the pixels we actually sample.
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
            float width = (uv.z - uv.x) * sprite.texture.width;
            float height = (uv.w - uv.y) * sprite.texture.height;
            if (width <= 0 || height <= 0) return Rect.zero;
            float scale = Mathf.Min(frame.width / width, frame.height / height);
            var size = new Vector2(width * scale, height * scale);
            return new Rect(frame.center - size * .5f, size);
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
                ui.LoadPortrait(member.Key);
            ui.LoadPortrait("Lucy");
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

        private void DismissBattleParty()
        {
            if (inspectedBattle == null) return;
            CloseParty();
            windowShow = false;
        }

        private const float PartyRowHeight = 30f;

        private void DrawBattleParty()
        {
            float scale = HudScale;
            float width = Mathf.Min(384f, Screen.width / scale);
            float height = Mathf.Min(Screen.height / scale - 8, battleParty == null ? 124 :
                132 + PartyRowHeight * (battleParty.Members.Length + Mathf.Min(8, battleParty.Hand)));
            var bounds = new Rect((Screen.width / scale - width) / 2f, (Screen.height / scale - height) / 2f, width, height);
            using (new HudScaleScope(scale))
            {
                GUILayout.BeginArea(bounds, partyWindowStyle);
                DrawBattlePartyContent();
                GUILayout.EndArea();
            }
            if (Event.current.type == EventType.Repaint)
                shield?.Place(new Rect(0, 0, Screen.width, Screen.height),
                    new Rect(bounds.position * scale, bounds.size * scale), dismissOnClick: true);
        }

        private void DrawBattlePartyContent()
        {
            var heading = GUILayoutUtility.GetRect(1, 40, GUILayout.ExpandWidth(true));
            var avatar = new Rect(heading.x, heading.y, 32, 32);
            Fill(avatar, new Color32(102, 92, 76, 255), 3);
            if (inspected.pixmap != null) GUI.DrawTexture(avatar, inspected.pixmap, ScaleMode.ScaleToFit);
            else GUI.Label(avatar, string.IsNullOrEmpty(inspected.userName) ? "?" : System.Globalization.StringInfo.GetNextTextElement(inspected.userName), avatarStyle);
            GUI.Label(new Rect(heading.x + 40, heading.y, heading.width - 120, 32), inspected.userName, headerStyle);
            bool close = GUI.Button(new Rect(heading.xMax - 64, heading.y + 2, 64, 27), Loc.Text("MD_RemotePartyPanel_Back"), smallButton);
            Fill(new Rect(heading.x, heading.yMax - 4, heading.width, 1), new Color32(133, 115, 84, 255), 0);
            if (battleParty == null || Time.unscaledTime - receivedAt > 5f)
                GUILayout.Label(Loc.Text("MD_RemotePartyPanel_Waiting"), mutedStyle);
            else
            {
                var template = BattleSystem.instance.ActWindow.Window.SkillButton.GetComponentInChildren<SkillButton>(true);
                var mana = GUILayoutUtility.GetRect(1, 32, GUILayout.ExpandWidth(true));
                GUI.Label(new Rect(mana.x, mana.y, 44, 28), Loc.Text("MD_RemotePartyPanel_Mana"), subTitleStyle);
                GUI.Label(new Rect(mana.x + 42, mana.y - 1, 40, 28), battleParty.Mana.ToString(), headerStyle);
                int pips = Mathf.Clamp(Mathf.Max(battleParty.Mana, battleParty.MaxMana), 0, 10);
                var previousColor = GUI.color;
                for (int i = 0; i < pips; i++)
                {
                    GUI.color = i < battleParty.Mana ? previousColor : new Color(.36f, .34f, .44f, .75f);
                    DrawSprite(new Rect(mana.x + 82 + 18 * i, mana.y + 4, 20, 20), template.OriginMP);
                }
                GUI.color = previousColor;
                battleScroll = GUILayout.BeginScrollView(battleScroll);
                var ally = BattleSystem.instance.AllyTeam.Chars.OfType<BattleAlly>().FirstOrDefault(a => a != null);
                foreach (var member in battleParty.Members)
                {
                    var rect = GUILayoutUtility.GetRect(1, PartyRowHeight, GUILayout.ExpandWidth(true));
                    DrawOwner(new Rect(rect.x, rect.y + 3, 33, 24), member.Key);
                    GUI.Label(new Rect(rect.x + 40, rect.y, 94, PartyRowHeight), member.Name + (member.Dead ? Loc.Text("MD_RemotePartyPanel_Down") : ""), playerNameStyle);
                    var hp = new Rect(rect.x + 132, rect.y + 6, Mathf.Max(1, rect.width - 132), 18);
                    Fill(hp, Color.black, 1);
                    float max = Mathf.Max(1, Mathf.Max(member.MaxHp, member.Hp));
                    DrawHealthSegment(hp, member.Recovery / max, ally?.HPMin?.sprite, new Color32(79, 165, 73, 255));
                    DrawHealthSegment(hp, member.Hp / max, ally?.UI.HP_Image?.sprite, new Color32(176, 37, 39, 255));
                    GUI.Label(hp, $"  {member.Hp} / {member.MaxHp}", playerNameStyle);
                }
                var section = GUILayoutUtility.GetRect(1, 30, GUILayout.ExpandWidth(true));
                GUI.Label(new Rect(section.x, section.y, 88, section.height), Loc.Format("MD_RemotePartyPanel_Hand", battleParty.Hand), subTitleStyle);
                Fill(new Rect(section.x + 74, section.center.y, section.width - 74, 1), edge, 0);
                foreach (var card in battleParty.Cards ?? Array.Empty<BattlePartyStatus.HandCard>())
                {
                    var slot = GUILayoutUtility.GetRect(1, PartyRowHeight, GUILayout.ExpandWidth(true));
                    var row = new Rect(slot.x, slot.y + 1, slot.width, PartyRowHeight - 2);
                    DrawSprite(row, template.Window.sprite);
                    var artRect = new Rect(row.x + row.width * .31f, row.y + 2, row.width * .63f, row.height - 4);
                    if (card.Key != null && handArt.TryGetValue(card.Key, out var art) && art != null)
                    {
                        Fill(new Rect(row.x + 1, artRect.y, artRect.x - row.x, artRect.height), skillStripColor, 0);
                        DrawSprite(artRect, art, true);
                        GUI.DrawTexture(new Rect(artRect.x, artRect.y, artRect.width * .64f, artRect.height), handArtFade);
                    }
                    DrawOwner(new Rect(row.x + 1, row.y + 2, 34, 24), card.Owner);
                    DrawSprite(new Rect(row.x + 33, row.y + 2, 7, 24), template.FaceLine.sprite);
                    GUI.Label(new Rect(row.x + 44, row.y, row.width - 82, row.height), card.Name, playerNameStyle);
                    var crystal = new Rect(row.xMax - 32, slot.y, 30, 30);
                    DrawSprite(crystal, template.OriginMP);
                    DrawManaCost(crystal, card.Cost);
                }
                GUILayout.EndScrollView();
            }
            if (close) CloseParty();
        }

        private void DrawManaCost(Rect crystal, int cost)
        {
            if (Event.current.type != EventType.Repaint) return;
            var label = new GUIContent(cost.ToString());
            var previousColor = GUI.contentColor;
            GUI.contentColor = Color.black;
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (x != 0 || y != 0)
                        manaStyle.Draw(new Rect(crystal.x + x, crystal.y + y, crystal.width, crystal.height),
                            label, false, false, false, false);
            GUI.contentColor = previousColor;
            manaStyle.Draw(crystal, label, false, false, false, false);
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
            var region = new Rect(uv.x, uv.y, width, height);
            if (crop)
            {
                // Native hand buttons use the sprite mesh. The atlas bounds alone lose its orientation.
                float shown = Mathf.Min(height, width * tex.width * rect.height / (rect.width * tex.height));
                region.y += (height - shown) / 2;
                region.height = shown;
                var rotation = sprite.packed ? sprite.packingRotation : SpritePackingRotation.None;
                if (rotation == SpritePackingRotation.Rotate180 || rotation == SpritePackingRotation.FlipHorizontal)
                {
                    region.x += region.width;
                    region.width = -region.width;
                }
                if (rotation == SpritePackingRotation.Rotate180 || rotation == SpritePackingRotation.FlipVertical)
                {
                    region.y += region.height;
                    region.height = -region.height;
                }
            }
            GUI.DrawTextureWithTexCoords(rect, tex, region);
        }

        private Rect BattleAvatarBounds(out float size, out float gap)
        {
            size = 40f * HudScale;
            gap = 4f * HudScale;
            if (BattlePartyStatusMessage.CurrentBattle == null) return Rect.zero;
            int count = ExchangeRecipientPicker.Teammates().Count();
            if (count == 0) return Rect.zero;
            var label = BattleSystem.instance.ActWindow?.CastlistAni;
            var rect = label == null ? null : label.transform as RectTransform;
            var canvas = rect == null ? null : rect.GetComponentInParent<Canvas>();
            var anchor = canvas == null ? new Rect(Screen.width, Screen.height * .22f, 0, 0) : BoundsOnScreen(rect, canvas);
            float margin = gap;
            if (count > 1) gap += 14f * HudScale * Mathf.SmoothStep(0, 1, aim);
            float width = count * size + (count - 1) * gap;
            float right = Mathf.Min(anchor.xMax, Screen.width) - 16f * HudScale;
            return new Rect(Mathf.Max(margin, right - width),
                Mathf.Clamp(anchor.yMin - margin - size, margin, Screen.height - size - margin), width, size);
        }

        private void DrawMapPartyTarget(Rect voteArea)
        {
            var mouse = Event.current.mousePosition;
            if (!CanInspectMap || voteArea.Contains(mouse) || !TryFindMapPlayer(mouse, out var player, out var hit)) return;
            GUI.Box(new Rect(hit.center.x - 76f, Mathf.Max(0, hit.y - 27f), 152f, 26f), Loc.Format("MD_RemotePartyPanel_ViewTeam", player.userName));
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
