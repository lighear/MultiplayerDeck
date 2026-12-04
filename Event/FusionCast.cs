using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    public sealed class FusionSkill : Skill_Extended
    {
        public override string DescExtended(string desc)
        {
            var recipe = FusionBook.Find(MySkill?.MySkill?.KeyID);
            return recipe == null ? Loc.Text("MD_Fusion_Preview") :
                string.Join("\n", recipe.Parts.Select(p => Loc.Format("MD_Fusion_Release", p.PlayerName ?? RelayRoulette.PlayerName(p.Player), p.SkillName)));
        }

        public override void SkillUseSingle(Skill skill, List<BattleChar> targets)
        {
            var recipe = FusionBook.Find(BattleSyncManager.GetSkillKey(skill));
            if (recipe != null) FusionCast.Start(recipe);
        }

        [HarmonyPatch(typeof(GDESkillData), "get_Name")]
        private static class CardTitle
        {
            private static void Postfix(GDESkillData __instance, ref string __result)
            {
                if (__result == "MD_Fusion_Title") __result = Loc.Text("MD_Fusion_Title");
            }
        }
    }

    internal sealed class FusionSignal : NetworkMessage
    {
        public string Battle, Cast, Card;
        public int Step, Seat;
        public bool Ack;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Battle); w.Write(Cast); w.Write(Card); w.Write(Step); w.Write(Seat); w.Write(Ack);
        }
        public override void Deserialize(BinaryReader r)
        {
            Battle = r.ReadString(); Cast = r.ReadString(); Card = r.ReadString();
            Step = r.ReadInt32(); Seat = r.ReadInt32(); Ack = r.ReadBoolean();
        }
        public override void Handle(RemotePlayer sender) => FusionCast.Receive(sender.steamUser.m_SteamID, this);
    }

    internal sealed class FusionCast
    {
        // The player who drew the Lucy card drives the sequence, including in a shared deck.
        // A saved local slot identifies the contributor even if LAN IDs change on reconnect.
        private static readonly Dictionary<string, FusionCast> casts = new Dictionary<string, FusionCast>();
        private static string battleId;
        private readonly FusionRecipe recipe;
        private readonly string id;
        private readonly ulong conductor;
        private readonly Dictionary<int, ulong> seats = new Dictionary<int, ulong>();
        private int working = -2, completed = -2, acknowledged = -2;
        private static ulong Self => NetworkEventSession.Self;
        private FusionCast(string id, FusionRecipe recipe, ulong conductor)
        {
            this.id = id; this.recipe = recipe; this.conductor = conductor;
        }

        private static bool InBattle(string battle)
        {
            if (battle == null || BattleSystem.instance == null || BattleSystem.instance.BattleEndBool ||
                battle != BattlePartyStatusMessage.CurrentBattle) return false;
            if (battleId != battle) { casts.Clear(); battleId = battle; }
            return true;
        }

        internal static void Start(FusionRecipe recipe)
        {
            var battle = BattlePartyStatusMessage.CurrentBattle;
            if (!InBattle(battle)) return;
            var cast = new FusionCast(Guid.NewGuid().ToString("N"), recipe, Self);
            casts.Add(cast.id, cast);
            BattleSystem.instance.StartCoroutine(cast.Conduct(battle));
        }

        private FusionSignal Signal(int step, bool ack) => new FusionSignal { Battle = battleId, Cast = id,
            Card = recipe.Card, Step = step, Seat = recipe.LocalPart, Ack = ack };

        private void Send(FusionSignal signal)
        {
            MessageDispatcher.Send(signal);
            Receive(Self, signal);
        }

        private IEnumerator Conduct(string battle)
        {
            for (int step = -1; step < recipe.Parts.Count; step++)
            {
                while (InBattle(battle))
                {
                    Send(Signal(step, false));
                    yield return new WaitForSecondsRealtime(.35f);
                    if (step < 0 ? seats.Count == recipe.Parts.Count : acknowledged == step) break;
                    if (TogetherManager.players.Count < recipe.Parts.Count) yield break;
                }
                if (!InBattle(battle)) yield break;
            }
        }

        internal static void Receive(ulong sender, FusionSignal signal)
        {
            if (!InBattle(signal.Battle)) return;
            if (!casts.TryGetValue(signal.Cast, out var cast))
            {
                var recipe = FusionBook.Find(signal.Card);
                if (recipe == null || signal.Ack || signal.Step != -1) return;
                casts.Add(signal.Cast, cast = new FusionCast(signal.Cast, recipe, sender));
            }
            if (signal.Step < -1 || signal.Step >= cast.recipe.Parts.Count || signal.Card != cast.recipe.Card) return;
            if (signal.Ack)
            {
                if (Self != cast.conductor || signal.Seat < 0 || signal.Seat >= cast.recipe.Parts.Count) return;
                if (signal.Step == -1) cast.seats[signal.Seat] = sender;
                else if (cast.seats.TryGetValue(signal.Step, out ulong owner) && owner == sender)
                    cast.acknowledged = Math.Max(cast.acknowledged, signal.Step);
                return;
            }
            if (sender != cast.conductor || (signal.Step >= 0 && signal.Step != cast.recipe.LocalPart)) return;
            if (cast.completed == signal.Step) cast.Send(cast.Signal(signal.Step, true));
            else if (cast.working < signal.Step)
            {
                cast.working = signal.Step;
                if (signal.Step == -1) BattleSystem.instance.StartCoroutine(cast.Perform(signal.Step));
                else BattleSystem.DelayInput(cast.Perform(signal.Step));
            }
        }

        private IEnumerator Perform(int step)
        {
            if (step == -1) yield return FusionCutIn.Show(recipe.Parts);
            else
            {
                var p = recipe.Parts[step];
                var skill = SkillSerializer.CreateSkillFromDTO(new SkillNetworkDTO { SkillKey = p.Key,
                    MasterKey = p.Master, ExtendedKey = p.Upgrade, Seed = p.Seed }, false);
                if (skill != null && !BattleSystem.instance.BattleEndBool)
                {
                    // Resolve a counting skill on its own slot before passing the turn to the next contributor.
                    skill.Counting = -skill.AllExtendeds.Sum(extension => extension.Counting);
                    yield return BattleSystem.instance.SkillRandomUseIenum(skill.Master, skill, Quick: false, UseButton: false);
                }
            }
            completed = step;
            Send(Signal(step, true));
        }
    }
}
