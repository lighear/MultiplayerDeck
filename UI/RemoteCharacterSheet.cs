using System;
using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using I2.Loc;
using MultiplayerDeck.Network.Messages;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // CharStatV4 reads and writes the local run in Update and in its prefab events.
    // Bind a separate copy of its widgets so the original Tab window keeps its own state.
    internal sealed class RemoteCharacterSheet : UI, IDropHandler
    {
        private CharStatV4 view;
        private RemoteSheetHover passiveHover;
        private BattleAlly previewActor;
        private static readonly System.Reflection.FieldInfo statFrame = HarmonyLib.AccessTools.Field(typeof(Character), "getstat_BeforeFrameCount");
        private static readonly System.Reflection.FieldInfo characterData = HarmonyLib.AccessTools.Field(typeof(Character), "_Data");
        private readonly List<CharFace> portraits = new List<CharFace>();
        private readonly List<Button> portraitButtons = new List<Button>();
        private PartyMemberStatus[] members = Array.Empty<PartyMemberStatus>();
        private LucyPartyStatus lucy;
        private int selected;
        private string owner;
        private FieldSystem field;
        private Animator inventoryAnimator;
        private bool previousHud, previousInventory;

        internal static RemoteCharacterSheet Open(string player)
        {
            var root = new GameObject("Teammate character sheet", typeof(RectTransform));
            root.SetActive(false);
            var sheet = root.AddComponent<RemoteCharacterSheet>();
            var rect = (RectTransform)root.transform;
            rect.SetParent(UIManager.inst.ActiveSlot.transform, false);
            Stretch(rect);
            sheet.owner = player;
            sheet.view = Instantiate(UIManager.inst.CharstatUI, rect, false).GetComponent<CharStatV4>();
            sheet.Prepare();
            sheet.HideLocalHud();
            UIManager.NewUI(sheet);
            Stretch(rect);
            return sheet;
        }

        public override void Start() { } // Registered before the first frame, like the Tab window.
        public override void Delete() => Dismiss();
        public override void SelfDestroy() => Dismiss();

        internal void Dismiss()
        {
            if (Destoryed) return;
            Destoryed = true;
            gameObject.SetActive(false);
            UIManager.AllUI.Remove(this);
            UIManager.UICheck();
            Destroy(gameObject);
        }

        void IDropHandler.OnDrop(PointerEventData e) { }

        private void HideLocalHud()
        {
            field = FieldSystem.instance;
            if (field != null) { previousHud = field.MainUICanvasOff; field.MainUICanvasOff = true; }
            inventoryAnimator = UIManager.inst.PartyInvenAni;
            if (inventoryAnimator != null)
            {
                previousInventory = inventoryAnimator.GetBool("Off");
                inventoryAnimator.SetBool("Off", true);
            }
        }

        private void OnDisable()
        {
            if (field != null) field.MainUICanvasOff = previousHud;
            if (inventoryAnimator != null) inventoryAnimator.SetBool("Off", previousInventory);
        }

        public override void InputKeyAction()
        {
            if (!GetThisActive) return;
            if (Input.GetKeyDown(UIManager.GetKeyValue(KeyCode.Tab))) { Dismiss(); return; }
            int pages = members.Length + 1;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(GamepadManager.XBOX_LB_KEY))
                Select((selected + pages - 1) % pages);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(GamepadManager.XBOX_RB_KEY))
                Select((selected + 1) % pages);
        }

        private void Prepare()
        {
            Silence(view.gameObject);
            view.gameObject.SetActive(true);
            // Native shortcuts for illustration, gifts and the local tabs belong to the editable sheet.
            foreach (var path in new[] { "KeyAlign", "PadKey", "Select/LBKey", "Select/RBKey" })
                view.transform.Find(path)?.gameObject.SetActive(false);
            // A player may already have opened the ordinary Tab sheet this run.
            foreach (var slot in view.CharFaceAlignTr) Clear(slot);
            Clear(view.LucyAlign);
            Clear(view.LucyFace.FaceAlign);
            Clear(view.ArkUpgradeAlign);
            foreach (var target in new[] { view.ChangeWindow, view.ChangeWindow_CharSkill,
                view.FriendShipObj, view.FriendShipLine, view.PassiveKeyObj, view.GoalIndexObj, view.BookImage.gameObject,
                view.BasicBtn.gameObject, view.ForgetBtn.gameObject })
                target.SetActive(false);
            foreach (var goal in view.GoalList) goal.SetActive(false);
            view.GoalTitle.text = Loc.Format("MD_RemoteCharacterSheet_Team", owner);
            view.GoalText.gameObject.SetActive(true);
            view.GoalText.text = Loc.Text("MD_RemoteCharacterSheet_Loading");
            view.BasicTitle.text = "<sprite name=Fix> " + ScriptLocalization.UI_Charinfo.FixedSkill;
            view.ResistTitle.text = ScriptLocalization.UI_CharInfo.Resistances;
            foreach (var button in new[] { view.IncreaseManaBtn, view.AddDrawSkillBtn, view.LevelUpBtn })
            {
                button.onClick = new Button.ButtonClickedEvent();
                button.interactable = false;
                button.enabled = true;
            }
            view.BG.color = new Color(0, 0, 0, .84f);
            view.BG.raycastTarget = true;
            passiveHover = RemoteSheetHover.Attach(view.PPreview.transform);
            var actorObject = new GameObject("Investigator preview");
            actorObject.SetActive(false);
            actorObject.transform.SetParent(transform, false);
            previewActor = actorObject.AddComponent<BattleAlly>();
            previewActor.Dummy = true;
            portraits.Add(view.LucyFace);
            portraitButtons.Add(Hit(view.LucyFace.transform, () => Select(0)));
            foreach (var slot in view.CharFaceAlignTr)
            {
                var face = Instantiate(view.FacePrefab, slot, false);
                Silence(face.gameObject);
                ((RectTransform)face.transform).anchoredPosition = Vector2.zero;
                int index = portraits.Count;
                portraits.Add(face);
                portraitButtons.Add(Hit(face.transform, () => Select(index)));
                face.gameObject.SetActive(false);
            }
            for (int i = 0; i < view.Selects.Count; i++)
            {
                int page = i;
                Hit(view.Selects[i], () => Select(page == 0 ? 0 : Mathf.Min(1, members.Length)));
            }
            var back = new GameObject("Close teammate sheet", typeof(RectTransform), typeof(Image), typeof(Button));
            var backRect = (RectTransform)back.transform;
            backRect.SetParent(transform, false);
            backRect.anchorMin = backRect.anchorMax = backRect.pivot = Vector2.up;
            backRect.anchoredPosition = new Vector2(20, -12);
            backRect.sizeDelta = new Vector2(245, 38);
            back.GetComponent<Image>().color = new Color(.10f, .12f, .18f, .96f);
            back.GetComponent<Button>().onClick.AddListener(Dismiss);
            var note = Label(backRect, Loc.Format("MD_RemoteCharacterSheet_Team", owner) + "  ×");
            note.richText = false;
            note.fontSize = 21;
            Select(0);
        }

        // Keep the prefab's graphics, localization and scroll layout. Its game-side
        // controllers and serialized click/drop callbacks belong to the local squad.
        private static void Silence(GameObject root)
        {
            foreach (var b in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && ((b.GetType().Assembly == typeof(CharStatV4).Assembly && b.GetType().Namespace != "I2.Loc") ||
                    b is EventTrigger || b is Button || (b is Selectable && !(b is Scrollbar)))) b.enabled = false;
        }

        private static Button Hit(Transform parent, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject("Inspect", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            go.GetComponent<Image>().color = Color.clear;
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(action);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = Vector3.one;
        }

        private TextMeshProUGUI Label(Transform parent, string value)
        {
            var obj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            Stretch((RectTransform)obj.transform);
            var text = obj.GetComponent<TextMeshProUGUI>();
            text.font = view.Name.font;
            text.fontSize = 18;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }

        private static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
        }

        private static void Portrait(Transform parent, string asset)
        {
            Clear(parent);
            if (!string.IsNullOrEmpty(asset))
                AddressableLoadManager.Instantiate(asset, AddressableLoadManager.ManageType.Stage, parent);
        }

        internal void Bind(LucyPartyStatus summary, PartyMemberStatus[] party)
        {
            string previous = selected > 0 ? members[selected - 1].Key : null;
            lucy = summary;
            members = party.Take(portraits.Count - 1).ToArray();
            var lucySkin = new GDECharacter_SkinData(summary?.Skin ?? GDEItemKeys.Character_Skin_Lucy);
            Portrait(view.LucyFace.FaceAlign, lucySkin.FaceOriginChar_Path);
            Portrait(view.LucyAlign, lucySkin.FaceOriginChar_Path);
            view.LucyFace.LevelUpAlarmObj.SetActive(false);
            for (int i = 1; i < portraits.Count; i++)
            {
                var face = portraits[i];
                face.gameObject.SetActive(i <= members.Length);
                if (i > members.Length) continue;
                var m = members[i - 1];
                var data = new GDECharacterData(m.Key);
                var skin = string.IsNullOrEmpty(m.Skin) ? null : new GDECharacter_SkinData(m.Skin);
                string small = skin?.FaceSmallChar_Path ?? data.FaceSmallChar_Path;
                bool full = string.IsNullOrEmpty(small);
                Portrait(face.FaceAlign, full ? (skin?.FaceOriginChar_Path ?? data.FaceOriginChar_Path) : small);
                face.FaceAlign.localScale = Vector3.one * (full ? .4f : 1f);
                face.HpBar.fillAmount = Fraction(m);
                face.LevelText.text = "Lv." + m.Level;
                face.LevelUpAlarmObj.SetActive(false);
                face.TooltipObj.SetActive(false);
                Equipment(face.Equip, m);
            }
            Clear(view.ArkUpgradeAlign);
            foreach (string key in summary?.ArkUpgrades ?? Array.Empty<string>())
            {
                var upgrade = Instantiate(view.ArkUpgradePrefab, view.ArkUpgradeAlign, false);
                var data = new GDEArkUpgradeData(key);
                SpriteInto(data.Icon_Path, upgrade.ItemIcon);
                upgrade.Tooltip.TooltipString = data.Name + "\n" + data.Desc;
            }
            Select(previous == null ? 0 : Array.FindIndex(members, m => m.Key == previous) + 1);
        }

        internal void Select(int index)
        {
            if (index < 0 || index > members.Length) return;
            selected = index;
            bool overview = index == 0;
            view.NowSelectNum = overview ? 0 : 1;
            view.NowCharIndex = index - 1;
            view.LucyPage.SetActive(overview);
            view.CharacterPage.SetActive(!overview);
            view.CharacterFace.SetActive(!overview);
            for (int i = 0; i < portraits.Count; i++) portraits[i].OverLine.SetActive(i == index);
            for (int i = 0; i < view.SelectEffects.Count; i++)
            {
                view.SelectEffects[i].SetActive(i == view.NowSelectNum);
                view.SelectText[i].color = i == view.NowSelectNum ? Color.white : Color.gray;
            }
            var pos = view.SelectBar.anchoredPosition;
            pos.x = view.Selects[view.NowSelectNum].anchoredPosition.x;
            view.SelectBar.anchoredPosition = pos;
            if (overview) ShowLucy();
            else ShowMember(members[index - 1]);
        }

        private void ShowLucy()
        {
            if (lucy != null)
            {
                view.IncreaseManaSoulStoneImage.sprite = view.AddDrawSkillSoulStoneImage.sprite = view.SoulStoneDisabledSprite;
                view.IncreaseManaSoulStoneText.text = lucy.ManaCost.ToString();
                view.AddDrawSkillSoulStoneText.text = lucy.DrawCost.ToString();
                view.LoopNum.text = lucy.Loop.ToString();
                view.DrawNum.text = lucy.Draw.ToString();
                view.SpeedNum.text = lucy.Speed.ToString();
                for (int i = 0; i < view.ManaAlign.childCount; i++)
                {
                    var slot = view.ManaAlign.GetChild(i);
                    slot.gameObject.SetActive(i < lucy.Mana);
                    slot.GetComponent<Image>().sprite = view.ManaSprite;
                }
            }
            else
            {
                view.LoopNum.text = view.DrawNum.text = view.SpeedNum.text = "—";
                foreach (Transform slot in view.ManaAlign) slot.gameObject.SetActive(false);
            }
            if (lucy != null || members.Length > 0)
                view.GoalText.text = members.Length == 0 ? Loc.Text("MD_RemoteCharacterSheet_NoMembers") : string.Join("  ·  ", members.Select(m => m.Name));
            view.LucySkillTitle.text = ScriptLocalization.System_Item.LucySkill + " (" + (lucy?.Skills?.Length ?? 0) + ")";
            var skin = new GDECharacter_SkinData(lucy?.Skin ?? GDEItemKeys.Character_Skin_Lucy);
            Cards(view.LucySkillAlign, lucy?.Skills, null, string.IsNullOrEmpty(skin.Face_SmallButton_Path) ?
                "Image/Character/SkillButton/Small/58 Lucy_Default" : skin.Face_SmallButton_Path);
        }

        private static float Fraction(PartyMemberStatus m) => m.MaxHp > 0 ? Mathf.Clamp01((float)m.Hp / m.MaxHp) : 0;
        private static string Percent(float x) => x.ToString("0.#") + "%";
        private static string PercentLines(float[] values) => values == null ? "—" : string.Join("\n", values.Select(Percent));

        private void ShowMember(PartyMemberStatus m)
        {
            var data = new GDECharacterData(m.Key);
            var skin = string.IsNullOrEmpty(m.Skin) ? null : new GDECharacter_SkinData(m.Skin);
            Portrait(view.CharacterFace.transform, skin?.BattleChar_Path ?? data.BattleChar_Path);
            view.Name.text = m.Name;
            view.Hp.text = m.Hp + "/" + m.MaxHp;
            view.HpBar.fillAmount = Fraction(m);
            view.LevelText.text = "Lv." + m.Level;
            view.LevelSoulNum.text = m.LevelCost.ToString();
            view.LevelSoulStoneImage.sprite = view.SoulStoneDisabledSprite;
            view.StatNum.text = string.Join("\n", new[] { m.Attack.ToString("0.#"), m.Healing.ToString("0.#"),
                Percent(m.Defense), Percent(m.Hit), Percent(m.Dodge), Percent(m.Critical), Percent(m.DeathResist) });
            view.ResistText.text = PercentLines(m.Resists);
            view.SuccessText.text = PercentLines(m.Chances);
            bool tank = data.Role.Key == GDEItemKeys.CharRole_Role_Tank;
            bool support = data.Role.Key == GDEItemKeys.CharRole_Role_Support;
            view.RoleImage.sprite = tank ? view.Role_DEF : support ? view.Role_SUP : view.Role_ATK;
            view.RoleText.text = tank ? ScriptLocalization.System_Character_Role.Tank :
                support ? ScriptLocalization.System_Character_Role.Sup : ScriptLocalization.System_Character_Role.Deal;
            view.PassiveLockObj.SetActive(m.Level <= 1 && !data.PassiveUnlockLV1);
            var info = new Character {
                KeyData = m.Key, Name = m.Name, Ally = true, LV = m.Level, Hp = m.Hp,
                PassiveName = m.PassiveName ?? data.PassiveName, PassiveDes = m.PassiveDescription ?? data.PassiveDes,
                G_get_stat = m.SkillStats ?? new Stat { maxhp = m.MaxHp, atk = m.Attack, reg = m.Healing,
                    def = m.Defense, hit = m.Hit, cri = m.Critical, dod = m.Dodge }
            };
            // The normal character initializer rolls starting skills and runs passive scripts.
            characterData.SetValue(info, data);
            previewActor.Info = info;
            previewActor.MyTeam = PlayData.TempBattleTeam;
            view.PassiveNameText.text = info.PassiveName;
            passiveHover.Bind(anchor => {
                var window = ToolTipWindow.WindowToolTip(view.PPreview.PassiveDesObject);
                window.GetComponent<PassiveUnlock>().Init(info, false);
                return window;
            });
            SpriteInto(data.PassiveIcon_Path, view.PassiveImage);
            Equipment(view.Equip, m);
            string face = skin?.Face_SmallButton_Path ?? data.Face_SmallButton_Path;
            Cards(view.FixedSkillAlign, new[] { m.FixedSkillKey }, new[] { m.FixedSkill }, face, new[] { m.FixedUpgrade });
            Cards(view.CharSkillAlign, m.SkillKeys, m.Skills, face, m.SkillUpgrades);
            view.ParamSkillNum.SetParameterValue("SkillNum", (m.Skills?.Length ?? 0).ToString());
            if (m.Buffs?.Length > 0) view.RoleText.text += "  ·  " + string.Join("、", m.Buffs);
        }

        private static void SpriteInto(string path, Image image)
        {
            image.enabled = !string.IsNullOrEmpty(path);
            if (image.enabled) AddressableLoadManager.LoadAsyncAction(path, AddressableLoadManager.ManageType.Stage, image);
        }

        private void Equipment(CharEquipInven inventory, PartyMemberStatus member)
        {
            var parent = inventory.Align.transform;
            Clear(parent);
            var keys = member.EquipKeys ?? Array.Empty<string>();
            var slotPrefab = Resources.Load<GameObject>("Prefebs/InventorySlot");
            var itemPrefab = Resources.Load<GameObject>("Prefebs/Item");
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                var slot = Instantiate(slotPrefab, parent, false).GetComponent<ItemSlot>();
                Silence(slot.gameObject);
                slot.DisableObj.SetActive(false);
                if (string.IsNullOrEmpty(key))
                {
                    slot.SlotImage.sprite = slot.EmptySprite;
                    slot.BarImage.gameObject.SetActive(false);
                    continue;
                }
                int rarity = member.EquipmentClasses != null && i < member.EquipmentClasses.Length
                    ? member.EquipmentClasses[i] : ItemBase.GetItem(key).ItemClassNum;
                if (rarity < 0 || rarity >= slot.ItemClass.Length || rarity >= slot.ItemBar.Length) rarity = 0;
                slot.SlotImage.sprite = slot.ItemClass[rarity];
                slot.BarImage.sprite = slot.ItemBar[rarity];
                slot.BarImage.gameObject.SetActive(true);
                var icon = Instantiate(itemPrefab, slot.transform, false).GetComponent<ItemObject>();
                Silence(icon.gameObject);
                icon.transform.SetAsFirstSibling();
                Stretch(icon.MyRect);
                icon.StackNum.gameObject.SetActive(false);
                icon.Uniden.SetActive(false);
                if (icon.TempItemAlarmObj != null) icon.TempItemAlarmObj.SetActive(false);
                SpriteInto(new GDEItem_EquipData(key).image_Path, icon.IconImage);
                string details = member.EquipmentDetails?.ElementAtOrDefault(i);
                RemoteSheetHover.Attach(slot.transform).Bind(anchor => {
                    if (string.IsNullOrEmpty(details)) return ToolTipWindow.itemTooltip(anchor, ItemBase.GetItem(key));
                    var popup = ToolTipWindow.NewToolTip(anchor, details, 350, Vector2.one, Vector2.one, Vector2.up);
                    if (ToolTipWindow.ModInfoCheck(key))
                        ToolTipWindow.ModInfoToolTip(key, popup.transform.Find("PlusTooltip"), "Item");
                    return popup;
                });
            }
        }

        private void Cards(Transform parent, string[] keys, string[] names, string face, string[] upgrades = null)
        {
            Clear(parent);
            int count = keys?.Length ?? names?.Length ?? 0;
            for (int i = 0; i < count; i++)
            {
                string key = keys?[i];
                if (string.IsNullOrEmpty(key) && string.IsNullOrEmpty(names?[i])) continue;
                var root = Instantiate(view.SkillBtn, parent, false);
                Silence(root);
                var card = root.GetComponent<SkillButtonMain>().Skillbutton;
                card.FaceObj.SetActive(false);
                card.WasteButton.SetActive(false);
                var skill = string.IsNullOrEmpty(key) ? null : new GDESkillData(key);
                card.Face_Small.gameObject.SetActive(true);
                SpriteInto(face, card.Face_Small);
                if (!string.IsNullOrEmpty(skill?.Image_1_Path)) SpriteInto(skill.Image_1_Path, card.SkillImage);
                else card.SkillImage.sprite = card.DefaultSkillSprite_button;
                // The stock skill label and MP are driven by combat animations. Use their
                // positions on the same prefab with static text for a read-only card.
                card.Name.enabled = false;
                card.MP.enabled = false;
                CardText(card.Name, skill?.Name ?? names?[i]);
                if (skill == null) continue;
                var master = parent == view.LucySkillAlign ? PlayData.BattleDummy : previewActor;
                var preview = CreateSkillPreview(key, master, upgrades?.ElementAtOrDefault(i), parent == view.FixedSkillAlign);
                bool quick = preview.NotCount;
                bool colorBlind = quick && SaveManager.NowData.GameOptions.ColorBlindness;
                card.MPIcon.sprite = colorBlind ? card.QuickMP_ColorBlindness : quick ? card.QuickMP : card.OriginMP;
                card.MPLight.sprite = colorBlind ? card.QuickMP_ColorBlindness_Additive : quick ? card.QuickMP_Additive : card.OriginMP_Additive;
                var cost = Label(card.MPIcon.rectTransform, preview.AP_OverloadViewOnly.ToString());
                cost.font = card.MP.font;
                cost.fontSize = card.MP.fontSize;
                cost.alignment = TextAlignmentOptions.Center;
                RemoteSheetHover.Attach(card.transform).Bind(anchor => ShowSkillDetails(anchor, preview));
            }
        }

        private Skill CreateSkillPreview(string key, BattleChar master, string upgrade, bool basic)
        {
            // Extensions can query Info.get_stat directly. Keep the peer's snapshot for
            // this calculation rather than letting the game recalculate it from our run.
            if (master == previewActor) statFrame.SetValue(master.Info, Time.frameCount);
            var random = UnityEngine.Random.state;
            try
            {
                var preview = Skill.TempSkill(key, master, master.MyTeam);
                preview.BasicSkill = basic;
                if (!string.IsNullOrEmpty(upgrade))
                {
                    var extension = Skill_Extended.DataToExtended(upgrade);
                    if (extension != null)
                    {
                        preview.ExtendedAdd_Battle(extension);
                        preview.CharinfoSkilldata.SKillExtended = extension;
                    }
                }
                return preview;
            }
            finally
            {
                // TempSkill generates a new seed even for a mouse-over preview.
                UnityEngine.Random.state = random;
            }
        }

        private GameObject ShowSkillDetails(Transform anchor, Skill preview)
        {
            if (preview.Master == previewActor) statFrame.SetValue(previewActor.Info, Time.frameCount);
            var random = UnityEngine.Random.state;
            try { return ToolTipWindow.SkillToolTip(anchor, preview, preview.Master, ForceManaView: true); }
            finally { UnityEngine.Random.state = random; }
        }

        private void CardText(TextMeshProUGUI native, string value)
        {
            // Keep text above the prefab's nested skill-art canvases.
            var button = native.GetComponentInParent<SkillButton>();
            var text = Label(button.transform, value);
            text.alignment = native.alignment;
            text.fontSize = native.fontSize;
            var target = text.rectTransform;
            Vector3[] corners = new Vector3[4];
            native.rectTransform.GetWorldCorners(corners);
            var min = button.transform.InverseTransformPoint(corners[0]);
            var max = button.transform.InverseTransformPoint(corners[2]);
            target.anchorMin = target.anchorMax = ((RectTransform)button.transform).pivot;
            target.pivot = Vector2.zero;
            target.anchoredPosition = min;
            target.sizeDelta = new Vector2(max.x - min.x, max.y - min.y);
        }

        internal bool ShowsLucy => selected == 0 && view.LucyPage.activeInHierarchy;
        internal bool Shows(PartyMemberStatus member) => selected > 0 && view.CharacterPage.activeInHierarchy &&
            view.Name.text == member.Name && view.Hp.text == member.Hp + "/" + member.MaxHp;
        internal RectTransform PortraitButton(int index) => (RectTransform)portraitButtons[index].transform;
    }
}
