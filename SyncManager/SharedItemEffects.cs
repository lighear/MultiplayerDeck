using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace MultiplayerDeck
{
    internal enum OpeningItem : byte { Thread, Legacy, Glass }

    internal sealed class OpeningItemReport : NetworkMessage
    {
        internal string Battle;
        internal bool RequestReply;
        internal readonly List<(SkillNetworkDTO Card, OpeningItem Item)> Marks = new List<(SkillNetworkDTO, OpeningItem)>();

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Battle);
            writer.Write(RequestReply);
            writer.Write(Marks.Count);
            foreach (var mark in Marks)
            {
                SkillSerializer.WriteDTO(writer, mark.Card);
                writer.Write((byte)mark.Item);
            }
        }

        public override void Deserialize(BinaryReader reader)
        {
            Battle = reader.ReadString();
            RequestReply = reader.ReadBoolean();
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 12)
                throw new InvalidDataException("Invalid opening item count");
            for (int i = 0; i < count; ++i)
            {
                var card = SkillSerializer.ReadDTO(reader);
                var item = (OpeningItem)reader.ReadByte();
                if (item > OpeningItem.Glass) throw new InvalidDataException("Invalid opening item");
                Marks.Add((card, item));
            }
        }

        public override void Handle(RemotePlayer sender) => SharedItemEffects.Receive(sender, this);
    }

    internal static class SharedItemEffects
    {
        // Legacy's native extension is otherwise indistinguishable from a disposable mark from another source.
        private sealed class LegacyOnce : Skill_Extended { public LegacyOnce() { Disposable = true; } }
        private static OpeningItemReport local;
        private static readonly Dictionary<ulong, OpeningItemReport> reports = new Dictionary<ulong, OpeningItemReport>();
        private static readonly Dictionary<SkillNetworkDTO, int[]> amounts = new Dictionary<SkillNetworkDTO, int[]>();
        private static BattleSyncManager Sync => BattleSyncManager.Instance;
        private static bool sent, applied;
        private static float nextRetry;

        internal static void Reset()
        {
            local = new OpeningItemReport();
            reports.Clear();
            amounts.Clear();
            sent = applied = false;
        }

        // Capture the actual selection in each native callback, including the glass's random choice.
        [HarmonyPatch]
        private static class OpeningItems
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var type in new[] { typeof(EItem.MagicThread), typeof(EItem.HighPriestsLegacy), typeof(PItem.WineGlass_CasinoDLC) })
                    yield return AccessTools.Method(type, "BattleStart");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var add = AccessTools.Method(typeof(Skill), nameof(Skill.ExtendedAdd_Battle), new[] { typeof(Skill_Extended) });
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(add))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = AccessTools.Method(typeof(SharedItemEffects), nameof(Attach));
                    }
                    yield return instruction;
                }
            }
        }

        private static Skill_Extended Attach(Skill card, Skill_Extended extension)
        {
            if (!Sync.SharedPilesActive || sent) return card.ExtendedAdd_Battle(extension);
            var item = extension is Extended_MagicThread ? OpeningItem.Thread :
                extension is Ex_WineGlass_CasinoDLC ? OpeningItem.Glass : OpeningItem.Legacy;
            var result = card.ExtendedAdd_Battle(item == OpeningItem.Legacy ? new LegacyOnce() : extension);
            local.Marks.Add((SkillSerializer.SkillToDTO(card), item));
            return result;
        }

        internal static void Receive(RemotePlayer sender, OpeningItemReport report)
        {
            var opening = Sync.battleStartDeckManager;
            if (!opening.Active || !opening.Combined || string.IsNullOrEmpty(opening.BattleId) || opening.BattleId != report.Battle ||
                sender == null || !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            reports[sender.steamUser.m_SteamID] = report;
            if (sent && report.RequestReply) Send(false);
        }

        private static void Send(bool requestReply)
        {
            local.Battle = Sync.battleStartDeckManager.BattleId;
            local.RequestReply = requestReply;
            MessageDispatcher.Send(local);
        }

        // Patch the iterator itself. Mono can inline the factory that BattleStart calls.
        [HarmonyPatch]
        private static class FirstTurn
        {
            private static MethodBase TargetMethod() =>
                AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(BattleSystem), "MyTurn"));

            private static bool Prefix(ref bool __result)
            {
                if (applied || !Sync.SharedPilesActive) return true;
                if (!sent)
                {
                    sent = true;
                    reports[TogetherManager.currentUser.steamUser.m_SteamID] = local;
                    Send(true);
                    nextRetry = Time.unscaledTime + 1f;
                }
                if (TogetherManager.players.All(p => reports.ContainsKey(p.steamUser.m_SteamID)))
                {
                    Apply();
                    return true;
                }
                if (Time.unscaledTime >= nextRetry)
                {
                    Send(true);
                    nextRetry = Time.unscaledTime + 1f;
                }
                __result = true;
                return false;
            }
        }

        private static void Apply()
        {
            foreach (var report in reports.Values)
                foreach (var mark in report.Marks)
                {
                    if (!amounts.TryGetValue(mark.Card, out var counts)) amounts[mark.Card] = counts = new int[3];
                    counts[(int)mark.Item]++;
                }
            applied = true;
            var team = BattleSystem.instance.AllyTeam;
            foreach (var card in team.Skills_Deck.Concat(team.Skills_UsedDeck).Concat(team.Skills)) Restore(card);
            if (amounts.Count > 0) Debug.Log($"[DeckSync] Opening items: {reports.Count} players, {amounts.Count} marked cards");
        }

        // A native draw clones the card and can coalesce extensions with the same name.
        [HarmonyPatch(typeof(BattleTeam), "_Add")]
        private static class AddToHand
        {
            private static void Prefix(Skill __0) => Restore(__0);
        }

        internal static void Restore(Skill card)
        {
            if (!applied || !Sync.SharedPilesActive || card?.MySkill == null ||
                !amounts.TryGetValue(SkillSerializer.SkillToDTO(card), out var counts)) return;
            for (int i = card.AllExtendeds.Count(e => e is Extended_MagicThread); i < counts[(int)OpeningItem.Thread]; i++)
                card.ExtendedAdd_Battle(new Extended_MagicThread());
            if (counts[(int)OpeningItem.Legacy] > 0 && !card.AllExtendeds.Any(e => e is LegacyOnce))
                card.ExtendedAdd_Battle(new LegacyOnce());
            for (int i = card.AllExtendeds.Count(e => e is Ex_WineGlass_CasinoDLC); i < counts[(int)OpeningItem.Glass]; i++)
                card.ExtendedAdd_Battle(Skill_Extended.DataToExtended(GDEItemKeys.SkillExtended_Ex_WineGlass_CasinoDLC));
        }
    }
}
