using System;
using System.Collections.Generic;
using System.Linq;
using DarkTonic.MasterAudio;
using GameDataEditor;
using Newtonsoft.Json;
using UnityEngine;

namespace MultiplayerDeck
{
    [Serializable]
    public sealed class FusionPart
    {
        public ulong Player;
        public string Master, Key, Upgrade, Skin, PlayerName, ArtworkVariant;
        public int Seed;
        public FusionTraits Traits;
        [JsonIgnore]
        public string SkillName => new GDESkillData(Key).Name;

        internal bool Matches(CharInfoSkillData record) => record?.SkillInfo != null && record.Seed == Seed &&
            (record.SkillInfo.KeyID == Key || record.SkillInfo.Key == Key);
    }

    [Serializable]
    public sealed class FusionRecipe
    {
        public string Card;
        public List<FusionPart> Parts = new List<FusionPart>();
        public int LocalPart;
        public bool PendingLearn;
    }

    [Serializable]
    public sealed class FusionBook : CustomValue
    {
        public List<FusionRecipe> Recipes = new List<FusionRecipe>();
        internal static FusionRecipe Find(string key) => PlayData.TSavedata?.GetCustomValue<FusionBook>()?.Recipes.Find(r => r.Card == key);
    }

    public sealed class FusionState : EventState
    {
        public List<FusionPart> Parts = new List<FusionPart>();
        public string Card;
    }

    public sealed class SkillFusion : NetworkEventPanel
    {
        internal const string Prefix = "S_MD_Fusion_";
        private static SelectSkillList learningWindow;
        private bool ordering;
        private int shownRevision = -1;
        private bool shownOrdering, shownPending;
        private string summary;
        protected override int ItemSlots => 0;
        protected override string Description => Loc.Text("MD_Fusion_Rules");
        public override bool IsFinished(EventState state) => ((FusionState)state).Card != null;
        public override void EventOpen()
        {
            foreach (var button in MyUI.ButtonList)
            {
                var delay = button.GetComponent<ClickDelay>();
                if (delay != null) delay.enabled = false;
            }
            Refresh();
        }

        private static bool Ready(FusionState state) => TogetherManager.players.Count >= 2 &&
            TogetherManager.players.All(p => state.Parts.Any(part => part.Player == p.steamUser.m_SteamID));

        protected override void Refresh()
        {
            var state = (FusionState)State;
            if (shownRevision == state.Revision &&
                shownOrdering == ordering && shownPending == Pending) return;
            shownOrdering = ordering;
            shownPending = Pending;
            if (shownRevision != state.Revision)
            {
                shownRevision = state.Revision;
                var lines = state.Parts.Select((p, i) => Loc.Format("MD_Fusion_Row", i + 1, p.PlayerName ?? RelayRoulette.PlayerName(p.Player), p.SkillName));
                summary = string.Join("\n", new[] { state.Card == null ? Description : Loc.Text("MD_Fusion_Done") }.Concat(lines));
            }
            var own = state.Parts.Find(p => p.Player == Self);
            bool open = state.Card == null;
            bool host = MultiplayerDeck_Plugin.IsLobbyOwner;
            if (ordering && open && host)
            {
                for (int i = 1; i <= 3; i++)
                {
                    var p = state.Parts.ElementAtOrDefault(i);
                    Option(i - 1, p == null ? "" : Loc.Format("MD_Fusion_Move", p.PlayerName ?? RelayRoulette.PlayerName(p.Player), p.SkillName), p != null, p != null);
                }
                Option(3, Loc.Text("MD_Fusion_Back"), true);
            }
            else
            {
                Option(0, Loc.Text("MD_Fusion_Pick"), open && own == null, open && own == null);
                Option(1, "", false, false);
                Option(2, Loc.Text("MD_Fusion_Order"), state.Parts.Count >= 2, open && host);
                Option(3, Loc.Text("MD_Fusion_Finish"), Ready(state), open && host);
            }
            Explain(summary);
        }

        protected override void Choose(int button)
        {
            var state = (FusionState)State;
            if (state.Card != null) return;
            if (ordering)
            {
                if (button == 3) ordering = false;
                else Submit("move", state.Revision.ToString(), button + 1);
            }
            else if (button == 0) Pick();
            else if (button == 2) ordering = true;
            else if (button == 3)
            {
                MasterAudio.PlaySound("S_TheLight_4");
                MasterAudio.PlaySound("DoorOpenNomal");
                Submit("finish", state.Revision.ToString());
            }
            Refresh();
        }

        private void Pick()
        {
            var cards = PlayData.Battleallys.SelectMany(a => a.Skills)
                .Where(s => s?.Master?.Info != null && s.Master != PlayData.BattleLucy).ToList();
            foreach (var key in PlayData.TSavedata.LucySkills)
                if (CanFuse(key)) cards.Add(Skill.TempSkill(key, PlayData.BattleLucy, PlayData.TempBattleTeam));
            SelectSkillList.NewSelectSkillList(true, Loc.Text("MD_Fusion_Pick"), cards, b =>
            {
                var skill = b.Myskill;
                var part = new FusionPart { Key = BattleSyncManager.GetSkillKey(skill),
                    Master = skill.Master == PlayData.BattleLucy ? "Lucy" : skill.Master.Info.KeyData,
                    Seed = skill.CharinfoSkilldata.Seed, Upgrade = skill.CharinfoSkilldata.SKillExtended?.Data?.Key,
                    Skin = CharacterSkinData.GetLucySkinData().Key };
                part.Traits = FusionTraits.Read(skill.MySkill, skill);
                part.ArtworkVariant = CharacterSkinData.GetVFXSkillData(part.Master, part.Key, out _)?.Key;
                bool owned = part.Master == "Lucy" ? PlayData.TSavedata.LucySkills.Contains(part.Key) :
                    Owner(part)?.SkillDatas.Any(part.Matches) == true;
                if (!Pending && owned && CanFuse(part.Key))
                    Submit("confirm", JsonConvert.SerializeObject(part));
            });
        }

        private static Character Owner(FusionPart part) => PlayData.TSavedata.Party.Find(c => c.KeyData == part.Master);
        internal static bool IsCombination(string key) => key?.StartsWith(Prefix, StringComparison.Ordinal) == true;
        // Each fusion event owns one stage-specific card. Only earlier stages can be ingredients.
        internal static FusionRecipe EarlierRecipe(string key, string outer) =>
            string.CompareOrdinal(key, outer) < 0 ? FusionBook.Find(key) : null;
        private static bool CanFuse(string key) => !string.IsNullOrEmpty(key) &&
            (!IsCombination(key) || EarlierRecipe(key, Prefix + StageSystem.instance.Map.StageData.Key) != null);

        public override bool Transact(EventState shared, ulong player, EventRequest request, EventReceipt receipt)
        {
            var state = (FusionState)shared;
            if (state.Card != null) return false;
            var own = state.Parts.Find(p => p.Player == player);
            switch (request.Action)
            {
                case "confirm":
                    if (own != null) return false;
                    var part = JsonConvert.DeserializeObject<FusionPart>(request.Key);
                    if (!CanFuse(part?.Key) || string.IsNullOrEmpty(part.Master)) return false;
                    part.Player = player;
                    part.PlayerName = RelayRoulette.PlayerName(player);
                    state.Parts.Add(part);
                    return true;
                case "move":
                    if (player != Self || request.Key != state.Revision.ToString() || request.Slot < 1 || request.Slot >= state.Parts.Count) return false;
                    var moved = state.Parts[request.Slot];
                    state.Parts.RemoveAt(request.Slot);
                    state.Parts.Insert(request.Slot - 1, moved);
                    return true;
                case "finish":
                    if (player != Self || !Ready(state) || request.Key != state.Revision.ToString()) return false;
                    state.Card = Prefix + StageSystem.instance.Map.StageData.Key;
                    return true;
                default: return false;
            }
        }

        public override void Accepted(LocalEventState local, EventRequest request)
        {
            if (request.Action == "confirm")
            {
                var part = JsonConvert.DeserializeObject<FusionPart>(request.Key);
                if (part.Master == "Lucy") PlayData.TSavedata.LucySkills.Remove(part.Key);
                else
                {
                    var skills = Owner(part)?.SkillDatas;
                    int slot = skills?.FindIndex(part.Matches) ?? -1;
                    if (slot >= 0) skills.RemoveAt(slot);
                }
                local.FusionOffering = part;
                MasterAudio.PlaySound("TW_Red_Fire2");
            }
        }

        internal static void OfferLearning()
        {
            if (learningWindow != null || FieldSystem.instance == null || StageSystem.instance?.Map == null ||
                BattleSystem.instance != null || PartyInventory.InvenM == null) return;
            var recipe = PlayData.TSavedata?.GetCustomValue<FusionBook>()?.Recipes.Find(r => r.PendingLearn);
            if (recipe == null) return;
            var team = PlayData.TempBattleTeam;
            var card = Skill.TempSkill(recipe.Card, PlayData.BattleLucy, team);
            learningWindow = SelectSkillList.NewSelectSkillList(false, I2.Loc.ScriptLocalization.System_Item.SkillAdd,
                new List<Skill> { card }, button =>
                {
                    if (!recipe.PendingLearn) return;
                    if (!PlayData.TSavedata.LucySkills.Contains(recipe.Card)) PlayData.TSavedata.LucySkills.Add(recipe.Card);
                    recipe.PendingLearn = false;
                });
        }

        public override bool SettleLocal(EventState shared, LocalEventState local)
        {
            var state = (FusionState)shared;
            if (state.Card == null || local.FusionOffering == null) return false;
            var book = PlayData.TSavedata.GetCustomValue<FusionBook>();
            if (book == null) PlayData.TSavedata.AddCustomValue(book = new FusionBook());
            if (!book.Recipes.Any(r => r.Card == state.Card))
            {
                book.Recipes.Add(new FusionRecipe { Card = state.Card, Parts = state.Parts, LocalPart = state.Parts.FindIndex(p => p.Player == Self),
                    PendingLearn = MultiplayerDeck_Plugin.IsLobbyOwner });
            }
            local.FusionOffering = null;
            return true;
        }
    }
}
