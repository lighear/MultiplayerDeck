using System.Collections;
using System.Linq;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MultiplayerDeck
{
    public partial class MultiplayerDeckMainUI
    {
        private static bool dropCourtyardMap, peerCheckedParty, peerEquipped, repeatRecruitment;

        private static bool skipResumeCheckHeartbeat;
        [HarmonyPatch(typeof(MessageDispatcher), nameof(MessageDispatcher.Send))]
        private static class SimulateSilentPeer
        {
            private static bool Prefix(NetworkMessage message) => !(skipResumeCheckHeartbeat && message is RoomHeartbeat);
        }

        private IEnumerator CheckRoomResume()
        {
            float limit = Time.realtimeSinceStartup + 100f;
            while ((TogetherManager.players.Count < 2 || !RoomDeparture.CanVoteResume) && Time.realtimeSinceStartup < limit) yield return null;
            if (!RoomDeparture.CanVoteResume) { Debug.LogError("[ResumeCheck] No eligible save"); yield break; }
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            var party = SaveManager.savemanager.TempSave.Party.Select(c => c.KeyData).ToArray();
            FieldSystem loadedMap = null;
            if (System.Environment.GetCommandLineArgs().Contains("-deck-preload"))
            {
                FindObjectOfType<MainSceneScript>().StartFunc();
                while (!RoomDeparture.OnAdventureMap && Time.realtimeSinceStartup < limit) yield return null;
                if (!RoomDeparture.CanVoteResume || !RoomDeparture.ShowInRoom)
                { Debug.LogError("[ResumeCheck] Missing vote on loaded map"); yield break; }
                loadedMap = FieldSystem.instance;
            }
            if (host)
            {
                RoomDeparture.ToggleResume();
                RoomDeparture.ToggleResume();
                if (RoomDeparture.ResumeVoted) { Debug.LogError("[ResumeCheck] Vote not withdrawn"); yield break; }
            }
            else
            {
                while (!TogetherManager.players.Any(p => RoomDeparture.Progress(p) == MemberProgress.ResumeReady) &&
                    Time.realtimeSinceStartup < limit) yield return null;
                yield return new WaitForSecondsRealtime(2);
                if (loadedMap == null && (FieldSystem.instance != null || !RoomDeparture.HasSave))
                { Debug.LogError("[ResumeCheck] Loaded before unanimous vote"); yield break; }
            }
            RoomDeparture.ToggleResume();
            while ((!RoomDeparture.OnAdventureMap || RoomDeparture.ShowInRoom) && Time.realtimeSinceStartup < limit) yield return null;
            if (!RoomDeparture.OnAdventureMap || RoomDeparture.ShowInRoom || !party.SequenceEqual(PlayData.TSavedata.Party.Select(c => c.KeyData)))
            { Debug.LogError("[ResumeCheck] Did not restore local party"); yield break; }
            if (!ReferenceEquals(loadedMap, null))
            {
                if (!ReferenceEquals(loadedMap, FieldSystem.instance)) { Debug.LogError("[ResumeCheck] Loaded map was replaced"); yield break; }
                Debug.Log("[ResumeCheck] PASS kept already-loaded map");
            }
            Debug.Log("[ResumeCheck] PASS loaded local party " + string.Join(",", party));
            if (PlayData.TSavedata.NowStageMapKey == GDEItemKeys.Stage_Stage_Crimson ||
                PlayData.TSavedata.NowStageMapKey == GDEItemKeys.Stage_Stage_Crimson_2)
            {
                if (VoteManager.Instance.HasActiveVote(VoteManager.VoteTheme.EnterCrimson))
                { Debug.LogError("[ResumeCheck] Entrance vote still active inside the wilderness"); yield break; }
                var other = TogetherManager.players.First(p => !p.IsUser(TogetherManager.currentUser.steamUser));
                OpenParty(other);
                while (partyStatus == null && Time.realtimeSinceStartup < limit) yield return null;
                if (partyStatus == null || partyStatus.Length == 0)
                { Debug.LogError("[ResumeCheck] Missing remote party after load"); yield break; }
                Debug.Log("[ResumeCheck] PASS no entrance vote, remote party " + other.userName + " " +
                    string.Join(",", partyStatus.Select(c => c.Key + "=" + c.Hp)));
                CloseParty();
            }
            if (!host)
            {
                skipResumeCheckHeartbeat = true;
                yield return new WaitForSecondsRealtime(38);
                skipResumeCheckHeartbeat = false;
                yield return new WaitForSecondsRealtime(7);
                var map = FieldSystem.instance;
                ResolveConnectionLoss(false);
                if (TogetherManager.ActiveLobby == null && map == FieldSystem.instance && !windowShow)
                    Debug.Log("[ResumeCheck] PASS continued solo on same map");
                yield break;
            }
            var peerName = TogetherManager.players.First(p => !p.IsUser(TogetherManager.currentUser.steamUser)).userName;
            limit = Time.realtimeSinceStartup + 60;
            while (!RoomPresence.Visible && Time.realtimeSinceStartup < limit) yield return null;
            if (!RoomPresence.Description.Contains(Loc.Format("MD_RoomPresence_TimedOut", peerName))) { Debug.LogError("[ResumeCheck] Missing timeout prompt"); yield break; }
            Debug.Log("[ResumeCheck] PASS silent peer prompt");
            while (RoomPresence.Visible && Time.realtimeSinceStartup < limit) yield return null;
            while (!RoomPresence.Visible && Time.realtimeSinceStartup < limit) yield return null;
            if (!RoomPresence.Description.Contains(Loc.Format("MD_RoomPresence_Left", peerName))) Debug.LogError("[ResumeCheck] Missing departure prompt");
            else
            {
                Debug.Log("[ResumeCheck] PASS departure prompt: " + RoomPresence.Description);
                yield return new WaitForSecondsRealtime(1);
                ScreenCapture.CaptureScreenshot("../userdata/connection-loss.png");
                yield return new WaitForSecondsRealtime(1);
                ResolveConnectionLoss(true);
                while (!RoomDeparture.AtTitle && Time.realtimeSinceStartup < limit) yield return null;
                if (RoomDeparture.AtTitle && windowShow && TogetherManager.ActiveLobby == null)
                    Debug.Log("[ResumeCheck] PASS returned to main menu with room panel open");
                else Debug.LogError("[ResumeCheck] Reconnect did not reach room panel");
            }
        }

        [HarmonyPatch(typeof(ArkCode), nameof(ArkCode.GoArk))]
        private static class RepeatRecruitmentRequest
        {
            private static void Postfix(ArkCode __instance)
            {
                if (!repeatRecruitment) return;
                repeatRecruitment = false;
                __instance.GoArk(); // A second source requests recruitment before the first coroutine creates its UI.
            }
        }

        private static int ScenePickerCount() => Resources.FindObjectsOfTypeAll<CharSelectMainUIV2>()
            .Count(p => p.gameObject.scene.isLoaded);

        public sealed class CourtyardPartyReady : NetworkMessage
        {
            internal bool Equipped;
            public override void Serialize(System.IO.BinaryWriter writer) => writer.Write(Equipped);
            public override void Deserialize(System.IO.BinaryReader reader) => Equipped = reader.ReadBoolean();
            public override void Handle(RemotePlayer sender)
            {
                if (Equipped) peerEquipped = true;
                else peerCheckedParty = true;
            }
        }

        [HarmonyPatch(typeof(StageMapMessage), nameof(StageMapMessage.Handle))]
        private static class MissFirstCourtyardMap
        {
            private static bool Prefix()
            {
                if (!dropCourtyardMap || MultiplayerDeck_Plugin.IsLobbyOwner) return true;
                dropCourtyardMap = false;
                Debug.Log("[CourtyardCheck] Dropped first map");
                return false;
            }
        }

        private IEnumerator CheckCourtyard()
        {
            float deadline = Time.realtimeSinceStartup + 210f;
            var run = RunCourtyard();
            while (Time.realtimeSinceStartup < deadline)
            {
                if (!run.MoveNext()) yield break;
                yield return run.Current;
            }
            dropCourtyardMap = false;
            Debug.LogError("[CourtyardCheck] Timed out, stage=" + PlayData.TSavedata?.NowStageMapKey +
                " generation=" + StageMapTransfer.CurrentGeneration + " scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                " room=" + RoomDeparture.Status + " blocked=" + RoomDeparture.BlockReason +
                " members=" + string.Join(", ", TogetherManager.players.Select(RoomDeparture.MemberLabel)) +
                " ark=" + (FindObjectOfType<ArkCode>() != null) + " modal=" + UIManager.NowActiveUI);
        }

        private bool CheckMapVoteLayout(int count)
        {
            var shieldRect = (RectTransform)transform.Find("Multiplayer UI input/Room button");
            var hitArea = BoundsOnScreen(shieldRect, shieldRect.GetComponentInParent<Canvas>());
            var map = MinimapBounds();
            bool clear = !windowShow && map.width > 0 && roomEntry.width > 0 && roomEntry.height == 34f * count &&
                !map.Overlaps(roomEntry) && !map.Overlaps(hitArea) &&
                hitArea.Contains(roomEntry.min + Vector2.one) && hitArea.Contains(roomEntry.max - Vector2.one);
            if (!clear) Debug.LogError("[CourtyardCheck] Vote layout: map=" + map + " votes=" + roomEntry + " shield=" + hitArea);
            return clear;
        }

        private static bool PressPortrait(RectTransform target)
        {
            var system = UnityEngine.EventSystems.EventSystem.current;
            var canvas = target.GetComponentInParent<Canvas>().rootCanvas;
            var screen = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                target.TransformPoint(target.rect.center));
            var pointer = new UnityEngine.EventSystems.PointerEventData(system) { position = screen };
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            system.RaycastAll(pointer, hits);
            var top = hits.FirstOrDefault().gameObject;
            if (top == null || UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(top) != target.gameObject)
            {
                Debug.LogError("[CourtyardCheck] Portrait at " + screen + " hit " + top);
                return false;
            }
            return UnityEngine.EventSystems.ExecuteEvents.Execute(target.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        }

        private static bool CheckHover(Transform area, System.Func<GameObject, bool> check, bool leaveOpen = false)
        {
            var hover = area.GetComponentInChildren<RemoteSheetHover>();
            if (hover == null) { Debug.LogError("[CourtyardCheck] Missing hover surface on " + area.name); return false; }
            var rect = (RectTransform)hover.transform;
            var canvas = rect.GetComponentInParent<Canvas>().rootCanvas;
            var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(
                canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center)) };
            var hits = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            var top = hits.FirstOrDefault().gameObject;
            if (top == null || ExecuteEvents.GetEventHandler<IPointerEnterHandler>(top) != hover.gameObject)
            { Debug.LogError("[CourtyardCheck] Hover on " + area.name + " hit " + top); return false; }
            ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            var popup = ToolTipWindow.ToolTip;
            bool ok = popup != null && popup.activeInHierarchy && check(popup);
            hits.Clear();
            EventSystem.current.RaycastAll(pointer, hits);
            top = hits.FirstOrDefault().gameObject;
            ok &= top != null && ExecuteEvents.GetEventHandler<IPointerEnterHandler>(top) == hover.gameObject;
            if (ok && leaveOpen) return true;
            ExecuteEvents.Execute(hover.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            if (!ok || ToolTipWindow.ToolTip != null)
            { Debug.LogError("[CourtyardCheck] Wrong or lingering tooltip for " + area.name); return false; }
            return true;
        }

        private static bool CheckCardAndSlotArt(CharStatV4 sheet, bool colorBlind, int rarity)
        {
            var quick = sheet.CharSkillAlign.GetChild(0).GetComponent<SkillButtonMain>().Skillbutton;
            var normal = sheet.CharSkillAlign.GetChild(1).GetComponent<SkillButtonMain>().Skillbutton;
            if (quick.MPIcon.sprite != (colorBlind ? quick.QuickMP_ColorBlindness : quick.QuickMP) ||
                quick.MPLight.sprite != (colorBlind ? quick.QuickMP_ColorBlindness_Additive : quick.QuickMP_Additive) ||
                normal.MPIcon.sprite != normal.OriginMP || normal.MPLight.sprite != normal.OriginMP_Additive)
            { Debug.LogError("[CourtyardCheck] Incorrect mana crystal or glow on " + sheet.name); return false; }
            foreach (var inventory in new[] { sheet.Equip, sheet.CharFaceAlignTr[1].GetComponentInChildren<CharFace>().Equip })
            {
                var slots = inventory.Align.transform;
                var filled = slots.GetChild(0).GetComponent<ItemSlot>();
                var empty = slots.GetChild(1).GetComponent<ItemSlot>();
                if (filled.SlotImage.sprite != filled.ItemClass[rarity] || filled.BarImage.sprite != filled.ItemBar[rarity] ||
                    !filled.BarImage.gameObject.activeSelf || empty.SlotImage.sprite != empty.EmptySprite || empty.BarImage.gameObject.activeSelf)
                { Debug.LogError("[CourtyardCheck] Incorrect equipment slot layers on " + sheet.name); return false; }
            }
            return true;
        }

        private IEnumerator RunCourtyard()
        {
            checkTurnDrawOrder = true;
            dropCourtyardMap = true;
            repeatRecruitment = true;
            peerCheckedParty = peerEquipped = false;
            while (TogetherManager.players.Count < 2 || SaveManager.NowData == null) yield return null;
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            string localSkin = host ? "skin_1" : "skin_3";
            string otherSkin = host ? "skin_3" : "skin_1";
            SaveManager.NowData.LucySkin = localSkin;
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("[CourtyardCheck] Room ready check: " + RoomDeparture.BlockReason);
            while (!RoomDeparture.CanToggle) yield return null;
            // The developer mod opens its command console by default in these test copies.
            var console = AccessTools.TypeByName("DebugMode.DebugMode");
            var consoleInstance = console != null ? FindObjectOfType(console) : null;
            var consoleVisible = consoleInstance != null ? AccessTools.Field(console, "windowShow") : null;
            if (consoleVisible?.FieldType == typeof(bool)) consoleVisible.SetValue(consoleInstance, false);
            yield return new WaitForSecondsRealtime(1f);
            ScreenCapture.CaptureScreenshot("../userdata/room-ready.png");
            yield return new WaitForEndOfFrame();
            if (host)
            {
                RoomDeparture.ToggleReady();
                RoomDeparture.ToggleReady();
                if (RoomDeparture.AmReady) { Debug.LogError("[CourtyardCheck] Ready cancellation failed"); yield break; }
                yield return new WaitForSecondsRealtime(2f);
                if (FieldSystem.instance != null) { Debug.LogError("[CourtyardCheck] Started before all ready"); yield break; }
            }
            RoomDeparture.ToggleReady();
            CharSelectMainUIV2 select;
            while ((select = FindObjectOfType<CharSelectMainUIV2>()) == null) yield return null;
            while (select.CharButtons.Count == 0) yield return null;
            if (!host)
            {
                select.OpenCharacterSkinUI();
                yield return new WaitForSecondsRealtime(1f);
                var skins = FindObjectOfType<CharacterSkinUI>();
                if (skins == null || ScenePickerCount() != 0)
                { Debug.LogError("[CourtyardCheck] Recruitment reopened underneath skin selection"); yield break; }
                skins.ESC();
                while ((select = FindObjectOfType<CharSelectMainUIV2>()) == null || select.CharButtons.Count == 0) yield return null;
            }
            Debug.Log("[CourtyardCheck] Selecting party");
            foreach (string key in new[] { host ? "Azar" : "Hein", "Joey" })
            {
                var button = select.CharButtons.First(b => b.data?.Key == key);
                button.Click(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { pointerId = -2 });
                yield return new WaitForSecondsRealtime(0.5f);
            }
            Debug.Log("[CourtyardCheck] Confirm selection, enabled=" + select.ApplyOn);
            if (repeatRecruitment || ScenePickerCount() != 1)
            { Debug.LogError("[CourtyardCheck] Expected one recruitment window after two requests"); yield break; }
            ScreenCapture.CaptureScreenshot("../userdata/room-select.png");
            yield return new WaitForEndOfFrame();
            if (!host)
            {
                var owner = TogetherManager.players.First(p => p != TogetherManager.currentUser);
                while (RoomDeparture.Progress(owner) != MemberProgress.Selected) yield return null;
                if (StageMapTransfer.CurrentGeneration != 0) { Debug.LogError("[CourtyardCheck] Premature departure"); yield break; }
                Debug.Log("[CourtyardCheck] PASS host waiting while peer is still choosing");
                yield return new WaitForSecondsRealtime(4f);
            }
            select.Apply();
            yield return new WaitForSecondsRealtime(1);
            var skills = FindObjectOfType<SkinSkillSelectWindow>();
            bool replaceLucy = MultiplayerDeck_Plugin.Setting("ReplaceInitialLucy");
            if (replaceLucy && skills != null) { Debug.LogError("[CourtyardCheck] Unexpected Lucy picker"); yield break; }
            if (skills != null) skills.Apply();
            yield return new WaitForSecondsRealtime(2);
            if (ScenePickerCount() != 0) { Debug.LogError("[CourtyardCheck] Second picker after confirming"); yield break; }
            Debug.Log("[CourtyardCheck] PASS single picker from concurrent recruitment requests through confirmation");
            if (host)
            {
                ScreenCapture.CaptureScreenshot("../userdata/room-wait.png");
                yield return new WaitForEndOfFrame();
            }
            Debug.Log("[CourtyardCheck] Recruitment state: party=" + PlayData.TSavedata?.Party?.Count +
                " started=" + PlayData.TSavedata?.GameStarted + " door=" + (FindObjectOfType<Door>() != null) +
                " stage=" + PlayData.TSavedata?.StageNum + " window=" + (FindObjectOfType<CharSelectMainUIV2>() != null));
            while (PlayData.TSavedata?.Party?.Count < 2) yield return null;
            if (PlayData.TSavedata.LucySkills.Contains(MultiplayerSkills.Teamwork) != replaceLucy)
            { Debug.LogError("[CourtyardCheck] Incorrect starting Lucy skill"); yield break; }
            foreach (var pair in MultiplayerSkills.ByCharacter)
            {
                var pool = PlayData.GetMySkills(pair.Key, false);
                if (pool.Any(card => pair.Value.Contains(card.KeyID)))
                { Debug.LogError("[CourtyardCheck] Generated skill in learning pool for " + pair.Key); yield break; }
            }
            Debug.Log("[CourtyardCheck] PASS starting Lucy skill and multiplayer character pools");
            var equipped = PlayData.TSavedata.Party[1].Equip;
            var originalEquipment = equipped[0];
            equipped[0] = ItemBase.GetItem("EnchantedRing");
            var learned = PlayData.TSavedata.Party[1].SkillDatas;
            var quickSkill = new CharInfoSkillData("S_Joey_0");
            learned.Insert(0, quickSkill);
            bool originalColorBlind = SaveManager.NowData.GameOptions.ColorBlindness;
            SaveManager.NowData.GameOptions.ColorBlindness = !host;
            MessageDispatcher.Send(new CourtyardPartyReady { Equipped = true });
            while (!peerEquipped) yield return null;
            while (StageMapTransfer.CurrentGeneration == 0 || StageSystem.instance?.Map?.StageData == null) yield return null;
            var map = StageSystem.instance.Map;
            uint checksum = 2166136261;
            foreach (var tile in map.MapObject)
                foreach (char c in tile.Info.Type.GetType().Name) checksum = unchecked((checksum ^ c) * 16777619u);
            Debug.Log("[CourtyardCheck] Map " + map.StageData.Key + " tiles " + map.MapObject.Length + " checksum " + checksum);
            var other = TogetherManager.players.First(p => p != TogetherManager.currentUser);
            PlayerController remote;
            while (!MultiLucySkelController.GetPlayerController(other.steamUser.m_SteamID, out remote) ||
                remote == null || remote.Spinedata?.Skeleton?.Skin?.Name != otherSkin) yield return null;
            if (remote.GetComponentsInChildren<LOS.LOSLightBase>(true).Length != 0)
            { Debug.LogError("[CourtyardCheck] Remote Lucy inherited local visibility lights"); yield break; }
            if (FieldSystem.instance.Playercontrol.Spinedata.Skeleton.Skin?.Name != localSkin)
            {
                Debug.LogError("[CourtyardCheck] Remote skin changed local Lucy");
                yield break;
            }
            Debug.Log("[CourtyardCheck] PASS Lucy skins local=" + localSkin + " remote=" + otherSkin);
            var deadline = Time.realtimeSinceStartup + 25f;
            RemotePlayer clicked = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                var renderer = remote.Spinedata.GetComponent<Renderer>();
                var camera = FieldSystem.instance.MainCamera;
                if (renderer != null && camera != null)
                {
                    var point = camera.WorldToScreenPoint(renderer.bounds.center);
                    if (TryFindMapPlayer(new Vector2(point.x, Screen.height - point.y), out clicked, out _)) break;
                }
                yield return null;
            }
            if (clicked != other) { Debug.LogError("[CourtyardCheck] Remote avatar hit test failed"); yield break; }
            var votes = VoteManager.Instance;
            while (votes.syncing) yield return null;
            votes.StartVoteFromNetwork(VoteManager.VoteTheme.NextStage);
            yield return new WaitForEndOfFrame();
            if (!CheckMapVoteLayout(1)) yield break;
            ScreenCapture.CaptureScreenshot("../userdata/next-stage-vote.png");
            yield return new WaitForEndOfFrame();
            // Exercise the withdraw label and an additional vote without transitioning the test map.
            votes.VoteFromNetwork(VoteManager.VoteTheme.NextStage, TogetherManager.currentUser.steamUser.m_SteamID, false);
            votes.StartVoteFromNetwork(VoteManager.VoteTheme.EnterCrimson);
            yield return new WaitForEndOfFrame();
            if (!CheckMapVoteLayout(2)) yield break;
            votes.AbortVote(VoteManager.VoteTheme.EnterCrimson);
            votes.AbortVote(VoteManager.VoteTheme.NextStage);
            Debug.Log("[CourtyardCheck] PASS collapsed votes and click area clear of minimap");
            OpenParty(clicked);
            deadline = Time.realtimeSinceStartup + 12f;
            while (partyStatus == null && Time.realtimeSinceStartup < deadline) yield return null;
            if (partyStatus == null) { Debug.LogError("[CourtyardCheck] Remote party request timed out"); yield break; }
            var leader = partyStatus.FirstOrDefault(c => c.Key == (host ? "Hein" : "Azar"));
            if (leader == null || leader.MaxHp <= 0 || leader.Skills == null || leader.SkillKeys == null || leader.SkillKeys.Any(string.IsNullOrEmpty) || leader.Equipment == null)
            {
                Debug.LogError("[CourtyardCheck] Wrong remote party");
                yield break;
            }
            if (!partySheet.ShowsLucy) { Debug.LogError("[CourtyardCheck] Did not open on Lucy"); yield break; }
            yield return new WaitForSecondsRealtime(0.5f);
            var sheet = partySheet.GetComponentInChildren<CharStatV4>(true);
            if (sheet.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text.Contains("XBOX_LB_KEY") || t.text.Contains("XBOX_RB_KEY")))
            { Debug.LogError("[CourtyardCheck] Visible shoulder hints on teammate sheet"); yield break; }
            if (!CheckHover(sheet.LucySkillAlign, popup => popup.GetComponent<SkillToolTip>() != null)) yield break;
            var equippedFace = sheet.CharFaceAlignTr[1].GetComponentInChildren<CharFace>();
            if (!CheckHover(equippedFace.Equip.Align.transform, popup => popup.GetComponent<ToolTipWindow>()?.Description.text == partyStatus[1].EquipmentDetails[0]))
                yield break;
            ScreenCapture.CaptureScreenshot("../userdata/teammate-lucy.png");
            yield return new WaitForEndOfFrame();
            for (int i = 1; i <= partyStatus.Length; i++)
            {
                if (!PressPortrait(partySheet.PortraitButton(i)) || !partySheet.Shows(partyStatus[i - 1]))
                { Debug.LogError("[CourtyardCheck] Wrong member after portrait click " + i); yield break; }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.2f);
            var member = partyStatus[1];
            if (sheet.transform.Find("KeyAlign").gameObject.activeInHierarchy)
            { Debug.LogError("[CourtyardCheck] Visible local shortcuts on teammate sheet"); yield break; }
            if (!CheckCardAndSlotArt(sheet, !host, equipped[0].ItemClassNum)) yield break;
            if (!CheckHover(sheet.FixedSkillAlign, popup => popup.GetComponent<SkillToolTip>()?.Values.SkillData.BasicSkill == true) ||
                !CheckHover(sheet.CharSkillAlign, popup => popup.GetComponent<SkillToolTip>()?.Values.data.Info.KeyData == member.Key) ||
                !CheckHover(sheet.Equip.Align.transform, popup => popup.GetComponent<ToolTipWindow>()?.Description.text == member.EquipmentDetails[0]) ||
                !CheckHover(sheet.PPreview.transform, popup => popup.GetComponent<PassiveUnlock>()?.Desc.text == member.PassiveDescription))
                yield break;
            Debug.Log("[CourtyardCheck] PASS hover details for Lucy, fixed skill, learned skill, equipment and passive");
            ScreenCapture.CaptureScreenshot("../userdata/teammate-investigator.png");
            yield return new WaitForEndOfFrame();
            if (!CheckHover(sheet.CharSkillAlign, popup => {
                var skill = popup.GetComponent<SkillToolTip>();
                return skill != null && skill.Values.data.GetStat.atk == member.Attack && !string.IsNullOrEmpty(skill.Desc.text);
            }, leaveOpen: true)) yield break;
            yield return new WaitForSecondsRealtime(.45f);
            ScreenCapture.CaptureScreenshot("../userdata/teammate-skill-hover.png");
            yield return new WaitForEndOfFrame();
            if (!PressPortrait(partySheet.PortraitButton(0)) || !partySheet.ShowsLucy || ToolTipWindow.ToolTip != null)
            { Debug.LogError("[CourtyardCheck] Failed to return to Lucy"); yield break; }
            Debug.Log("[CourtyardCheck] PASS Lucy and both native portrait targets");
            Debug.Log("[CourtyardCheck] PASS inspected " + leader.Key + " HP " + leader.Hp + "/" + leader.MaxHp);
            CloseParty();
            yield return null;
            UIManager.CharstatOpen();
            yield return null;
            var local = UIManager.inst.CharstatUI.GetComponent<CharStatV4>();
            if (!local.isActiveAndEnabled || !local.LucyPage.activeInHierarchy || local.CharInfos[0].AllyCharacter.Info.KeyData != (host ? "Azar" : "Hein"))
            { Debug.LogError("[CourtyardCheck] Local Tab sheet was not restored"); yield break; }
            local.CharInfos[1].Click();
            yield return new WaitForSecondsRealtime(.2f);
            if (!CheckCardAndSlotArt(local, !host, equipped[0].ItemClassNum)) yield break;
            UIManager.CharstatClose();
            Debug.Log("[CourtyardCheck] PASS native and remote swift crystals, rarity bars and empty slots; color blindness=" + !host);
            if (host)
            {
                var eventPage = UIManager.InstantiateActiveAddressable(UIManager.inst.AR_RandomEventMainUI,
                    AddressableLoadManager.ManageType.Stage).GetComponent<RandomEventUI>();
                eventPage.EventInit(GDEItemKeys.RandomEvent_RE_BigJar);
                MessageDispatcher.Send(new CourtyardPartyReady());
                while (!FieldBattleLaunch.WaitingForChoice) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                if (eventPage == null || !eventPage.isActiveAndEnabled || FieldSystem.instance.BattleStartFlag || BattleSystem.instance != null)
                { Debug.LogError("[CourtyardCheck] Encounter interrupted event"); yield break; }
                eventPage.Delete();
                Debug.Log("[CourtyardCheck] PASS host finished event after peer proposed battle");
            }
            else
            {
                while (!peerCheckedParty) yield return null;
                FieldSystem.instance.BattleStart_MapEnemy(map.StageData.BattleMap.Key);
                var choice = UIManager.InstantiateActive(UIManager.inst.SelectItemUI).GetComponent<SelectItemUI>();
                string key = GDEItemKeys.Item_Misc_Item_Key;
                int previousKeys = PartyInventory.InvenM.FindItem(key);
                choice.Init(new System.Collections.Generic.List<ItemBase> { ItemBase.GetItem(key), ItemBase.GetItem("EnchantedRing") });
                while (!FieldBattleLaunch.WaitingForChoice) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                if (!choice.isActiveAndEnabled || !FieldBattleLaunch.WaitingForChoice)
                { Debug.LogError("[CourtyardCheck] Encounter interrupted chest choice"); yield break; }
                choice.myInven.Align.GetComponentInChildren<RandomItemBtn>().OnPointerClick();
                yield return new WaitForSecondsRealtime(1f);
                var reward = FindObjectOfType<RewardInven>();
                if (reward == null || !FieldBattleLaunch.WaitingForChoice || BattleSystem.instance != null)
                { Debug.LogError("[CourtyardCheck] Encounter interrupted reward"); yield break; }
                reward.MyInven.ToInventory();
                if (PartyInventory.InvenM.FindItem(key) != previousKeys + 1)
                { Debug.LogError("[CourtyardCheck] Chest reward not collected exactly once"); yield break; }
                Debug.Log("[CourtyardCheck] PASS chest choice and reward preserved before battle");
            }
            equipped[0] = originalEquipment;
            learned.Remove(quickSkill);
            SaveManager.NowData.GameOptions.ColorBlindness = originalColorBlind;
            bool deckNoticeCaptured = false;
            while (BattleSystem.instance?.ActWindow?.On != true || !BattleSyncManager.Instance.battleStartDeckManager.deckReceived ||
                BattleSystem.instance.AllyTeam.Skills.Count == 0)
            {
                if (!deckNoticeCaptured && BattleSyncManager.Instance.battleStartDeckManager.Waiting)
                {
                    ScreenCapture.CaptureScreenshot("../userdata/room-deck.png");
                    deckNoticeCaptured = true;
                }
                yield return null;
            }
            var opening = BattleSyncManager.Instance.battleStartDeckManager;
            if (PlayData.TSavedata.StageBattleNum != 1 ||
                !PlayData.TSavedata.EnemyQueueList.Contains(BattleSystem.instance.MainQueueData.Key))
            { Debug.LogError("[CourtyardCheck] Random encounter missing from native stage history"); yield break; }
            var team = BattleSystem.instance.AllyTeam;
            if (!opening.Combined && team.Skills.Concat(team.Skills_Deck).Concat(team.Skills_UsedDeck)
                .Any(s => s.MySkill.User == (host ? "Hein" : "Azar")))
            { Debug.LogError("[CourtyardCheck] Foreign investigator card in private deck"); yield break; }
            Debug.Log("[CourtyardCheck] Opening deck mode: " + (opening.Combined ? "merged" : "private"));
            Debug.Log("[CourtyardCheck] PASS " + BattleSystem.instance.MainQueueData.Key + " battle " +
                BattleSyncManager.Instance.battleStartDeckManager.BattleId + " hand " + BattleSystem.instance.AllyTeam.Skills.Count);
            if (BattleSyncManager.Instance.SharedPilesActive) yield return CheckSharedCombat(host, BattleSystem.instance.AllyTeam);
        }

        // Deliberately hold the host's first ordinary draw until the peer has tried to open prophecy.
        private static bool checkTurnDrawOrder, releaseHostDraw, openingProphecyDone, pickContestedCard;
        public sealed class CourtyardProphecyProgress : NetworkMessage
        {
            internal enum Step : byte { WaitingForDraw, OpeningPickDone, BothPicking }
            internal Step Progress;
            public override void Serialize(System.IO.BinaryWriter writer) => writer.Write((byte)Progress);
            public override void Deserialize(System.IO.BinaryReader reader) => Progress = (Step)reader.ReadByte();
            public override void Handle(RemotePlayer sender)
            {
                if (!MultiplayerDeck_Plugin.IsLobbyOwner || !(checkTurnDrawOrder || courtyardCombatCheck)) return;
                if (Progress == Step.WaitingForDraw) releaseHostDraw = true;
                if (Progress == Step.OpeningPickDone) openingProphecyDone = true;
                if (Progress == Step.BothPicking) pickContestedCard = true;
            }
        }

        [HarmonyPatch(typeof(BattleTeam), "_DrawAction")]
        private static class DelayCourtyardHostDraw
        {
            private static void Postfix(BattleTeam __instance, ref IEnumerator __result)
            {
                if (checkTurnDrawOrder && MultiplayerDeck_Plugin.IsLobbyOwner && !releaseHostDraw &&
                    BattleSyncManager.Instance.SharedPilesActive && __instance == BattleSystem.instance.AllyTeam)
                    __result = Wait(__result);
            }
            private static IEnumerator Wait(IEnumerator original)
            {
                float limit = Time.realtimeSinceStartup + 20f;
                while (!releaseHostDraw && Time.realtimeSinceStartup < limit) yield return null;
                if (!releaseHostDraw) Debug.LogError("[CourtyardCheck] Peer did not reach prophecy during host draw");
                yield return original;
            }
        }

        [HarmonyPatch(typeof(BattleSyncPassive), nameof(BattleSyncPassive.Turn))]
        private static class CheckOpeningProphecy
        {
            private static void Postfix()
            {
                if (!checkTurnDrawOrder || MultiplayerDeck_Plugin.IsLobbyOwner || !BattleSyncManager.Instance.SharedPilesActive) return;
                checkTurnDrawOrder = false;
                var battle = BattleSystem.instance;
                BattleSystem.DelayInput(P_Priest._Oracle(battle.AllyTeam.AliveChars[0]));
                battle.StartCoroutine(PickAfterHostDraw());
            }

            private static IEnumerator PickAfterHostDraw()
            {
                float limit = Time.realtimeSinceStartup + 15f;
                while (!SharedProphecy.WaitingForParty && Time.realtimeSinceStartup < limit) yield return null;
                if (!SharedProphecy.WaitingForParty || FindObjectOfType<SelectSkillList>() != null)
                { Debug.LogError("[CourtyardCheck] Prophecy opened before ordinary draws finished"); yield break; }
                MessageDispatcher.Send(new CourtyardProphecyProgress { Progress = CourtyardProphecyProgress.Step.WaitingForDraw });
                while (FindObjectOfType<SelectSkillList>() == null && Time.realtimeSinceStartup < limit) yield return null;
                var picker = FindObjectOfType<SelectSkillList>();
                if (picker == null || SharedProphecy.WaitingForParty) { Debug.LogError("[CourtyardCheck] Prophecy did not reopen"); yield break; }
                picker.GetComponentsInChildren<SkillButton>().First(b => b.ClickDelegate != null).Click();
                while (picker != null && picker.isActiveAndEnabled) yield return null;
                openingProphecyDone = true;
                MessageDispatcher.Send(new CourtyardProphecyProgress { Progress = CourtyardProphecyProgress.Step.OpeningPickDone });
                Debug.Log("[CourtyardCheck] PASS ordinary opening draws finished before prophecy");
            }
        }

        private static bool courtyardCombatCheck;
        private static int heinRepeats;

        [HarmonyPatch(typeof(P_Hein), nameof(P_Hein.PassiveAttack))]
        private static class CountHeinRepeats
        {
            private static void Postfix()
            {
                if (courtyardCombatCheck) heinRepeats++;
            }
        }

        private IEnumerator CheckSharedCombat(bool host, BattleTeam team)
        {
            courtyardCombatCheck = true;
            var battle = BattleSystem.instance;
            var actor = team.AliveChars[0];
            var enemy = battle.EnemyList[0];
            string[] keys = { "S_Joey_0", "S_Hein_1" };
            float until = Time.realtimeSinceStartup + 30f;
            while (!openingProphecyDone && Time.realtimeSinceStartup < until) yield return null;
            if (!openingProphecyDone) { Debug.LogError("[CourtyardCheck] Missing opening prophecy"); yield break; }
            checkTurnDrawOrder = false;
            SkillButton Button(string key) => FindObjectsOfType<SkillButton>().FirstOrDefault(b =>
                b.GetComponentInParent<SelectSkillList>() != null && BattleSyncManager.GetSkillKey(b.Myskill) == key);
            if (host)
            {
                team.Skills_Deck.Clear();
                team.Skills_UsedDeck.Clear();
                foreach (string key in keys) team.Skills_Deck.Add(Skill.TempSkill(key, actor, team));
                enemy.HP = 1;
                battle.StartCoroutine(P_Priest._Oracle(actor));
                while ((!pickContestedCard || Button(keys[0]) == null) && Time.realtimeSinceStartup < until) yield return null;
                if (!pickContestedCard || Button(keys[0]) == null) { Debug.LogError("[CourtyardCheck] Missing simultaneous pick"); yield break; }
                Button(keys[0]).Click();
                courtyardCombatCheck = false;
                yield break;
            }
            while (team.Skills_Deck.Count != 2 || !keys.SequenceEqual(team.Skills_Deck.Select(BattleSyncManager.GetSkillKey)))
            {
                if (Time.realtimeSinceStartup > until) { Debug.LogError("[CourtyardCheck] Missing prophecy fixture"); yield break; }
                yield return null;
            }
            int hand = team.Skills.Count, callbacks = 0;
            battle.StartCoroutine(P_Priest._Oracle(actor, PlusDel: button => callbacks++));
            while (Button(keys[0]) == null && Time.realtimeSinceStartup < until) yield return null;
            if (Button(keys[0]) == null) { Debug.LogError("[CourtyardCheck] Missing original prophecy menu"); yield break; }
            MessageDispatcher.Send(new CourtyardProphecyProgress { Progress = CourtyardProphecyProgress.Step.BothPicking });
            while (team.Skills_Deck.Count != 1 && Time.realtimeSinceStartup < until) yield return null;
            Button(keys[0]).Click();
            while ((Button(keys[0]) != null || Button(keys[1]) == null) && Time.realtimeSinceStartup < until) yield return null;
            if (Button(keys[0]) != null || Button(keys[1]) == null) { Debug.LogError("[CourtyardCheck] Stale prophecy menu"); yield break; }
            Button(keys[1]).Click();
            while (callbacks == 0 && Time.realtimeSinceStartup < until) yield return null;
            if (callbacks != 1 || team.Skills.Count != hand + 1 || team.Skills_Deck.Count != 0 ||
                BattleSyncManager.GetSkillKey(team.Skills.Last()) != keys[1])
            { Debug.LogError("[CourtyardCheck] Prophecy allocation or callback failed"); yield break; }
            Debug.Log("[CourtyardCheck] PASS stale prophecy offer, one selected draw and callback");
            actor.Info.LV = Mathf.Max(2, actor.Info.LV);
            var attack = Skill.TempSkill("S_Hein_1", actor, team);
            attack.PlusHit = true;
            yield return battle.StartCoroutine(battle.ForceAction(attack, enemy, false, false, true));
            until = Time.realtimeSinceStartup + 12f;
            while (heinRepeats == 0 && Time.realtimeSinceStartup < until) yield return null;
            if (heinRepeats != 1) Debug.LogError("[CourtyardCheck] Missing or duplicate Hein follow-up");
            else Debug.Log("[CourtyardCheck] PASS client Hein earned one native follow-up");
            courtyardCombatCheck = false;
        }
    }
}
