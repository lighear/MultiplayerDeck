using System.IO;
using HarmonyLib;
using UnityEngine;

namespace MultiplayerDeck.Network.Messages
{
    public sealed class BloodMistMessage : NetworkMessage
    {
        private int stage, level, option, curses, added, sequence;
        private bool pouch, doubleBoss, shuffleLimit;
        private int enemyHP, storePrice, overlap, skillMinimum;
        private static readonly System.Reflection.FieldInfo addedCount = AccessTools.Field(typeof(BloodyMist), "AddedNum");
        private static int issued, received;
        private static ILobby previousLobby;
        private static float nextSend;
        internal static BloodMistMessage Capture()
        {
            var save = PlayData.TSavedata;
            var mist = save?.bMist;
            return new BloodMistMessage { stage = save?.StageNum ?? -1, level = mist?.Level ?? -1,
                enemyHP = mist?.RuleChange.EnemyPerStat.MaxHP ?? 0, storePrice = mist?.RuleChange.StorePricePer ?? 0,
                overlap = mist?.RuleChange.OverlapSkillLimit ?? 0, skillMinimum = mist?.RuleChange.CharacterSkillMin ?? 0,
                shuffleLimit = mist?.RuleChange.UseShuffleLimit ?? false, option = mist?.Level3_Option ?? -1, curses = mist?.CurseCardNum ?? 0, added = mist == null ? 0 : (int)addedCount.GetValue(mist),
                pouch = mist?.Dropartifactpouch ?? false, doubleBoss = mist?.Level4DoubleBoss ?? false, sequence = ++issued };
        }

        internal static void Tick()
        {
            var lobby = TogetherManager.ActiveLobby;
            if (previousLobby != lobby) { previousLobby = lobby; received = 0; nextSend = 0; }
            if (lobby == null || !lobby.IsOwner() || FieldSystem.instance == null || BattleSystem.instance != null ||
                PlayData.TSavedata == null || Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 1f;
            MessageDispatcher.Send(Capture());
        }

        internal void Apply(bool entering)
        {
            var save = PlayData.TSavedata;
            if (save == null || (!entering && stage != save.StageNum) || sequence < received || level < -1 || level > 4) return;
            received = sequence;
            if (level < 0) { save.bMist = null; return; }
            var mist = save.bMist ?? (save.bMist = new BloodyMist());
            bool changed = mist.Level != level;
            // Run each newly earned tier once so each party receives its own vanilla rewards and rules.
            // The base game caps IncreaseLevel at three on profiles without the fourth tier.
            while (mist.Level < System.Math.Min(level, 3)) mist.IncreaseLevel();
            if (mist.Level == 3 && level == 4)
            {
                if (SaveManager.NowData.unlockList.UnlockSpecialRuleKey.Contains("BloodyMistLV4")) mist.IncreaseLevel();
                else
                {
                    // Tier four grants one passive slot. Calling IncreaseLevel on a locked profile would grant tier three again.
                    save.ArkPassivePlus++;
                    save.Passive_Itembase.Add(null);
                }
            }
            mist.Level = level;
            if (entering) Debug.Log("[BloodMist] Opening tier " + level + ", enemy HP bonus " + enemyHP + ", stage " + stage);
            mist.Level3_Option = option;
            mist.RuleChange.EnemyPerStat.MaxHP = enemyHP;
            mist.RuleChange.StorePricePer = storePrice;
            mist.RuleChange.OverlapSkillLimit = overlap;
            mist.RuleChange.CharacterSkillMin = skillMinimum;
            mist.RuleChange.UseShuffleLimit = shuffleLimit;
            if (entering || changed)
            {
                mist.CurseCardNum = curses;
                addedCount.SetValue(mist, added);
                mist.Dropartifactpouch = pouch;
                mist.Level4DoubleBoss = doubleBoss;
            }
        }

        public override void Serialize(BinaryWriter w)
        {
            w.Write(stage); w.Write(level); w.Write(option); w.Write(curses); w.Write(added);
            w.Write(pouch); w.Write(doubleBoss); w.Write(sequence);
            w.Write(enemyHP); w.Write(storePrice); w.Write(overlap); w.Write(skillMinimum); w.Write(shuffleLimit);
        }
        public override void Deserialize(BinaryReader r)
        {
            stage = r.ReadInt32(); level = r.ReadInt32(); option = r.ReadInt32();
            curses = r.ReadInt32(); added = r.ReadInt32(); pouch = r.ReadBoolean();
            doubleBoss = r.ReadBoolean(); sequence = r.ReadInt32();
            enemyHP = r.ReadInt32(); storePrice = r.ReadInt32(); overlap = r.ReadInt32();
            skillMinimum = r.ReadInt32(); shuffleLimit = r.ReadBoolean();
        }
        public override void Handle(RemotePlayer sender)
        {
            var lobby = TogetherManager.ActiveLobby;
            if (lobby != null && !lobby.IsOwner() && sender != null && sender.IsUser(lobby.ownerID) &&
                FieldSystem.instance != null && BattleSystem.instance == null) Apply(false);
        }

        [HarmonyPatch(typeof(BloodyMist), "BattleEnd")]
        private static class FieldReward
        {
            private static bool Prefix(BloodyMist __instance)
            {
                // Standalone practice has no field or boss reward callback.
                if (FieldSystem.instance != null || !MultiplayerDeck_Plugin.IsMultiplayer) return true;
                __instance.RuleChange.Shuffle = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(BloodyMist), "AddBloodMistToDeck")]
        private static class SharedCurseCards
        {
            private static bool Prefix(BloodyMist __instance, int __0)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner) return true;
                addedCount.SetValue(__instance, __0);
                return false;
            }
        }

        [HarmonyPatch(typeof(BloodyMist), "DoubleBattle")]
        private static class SecondBoss
        {
            // Preserve local story callbacks. Only the host starts the randomly selected encounter.
            private static System.Collections.Generic.IEnumerable<CodeInstruction> Transpiler(System.Collections.Generic.IEnumerable<CodeInstruction> instructions)
            {
                var start = AccessTools.Method(typeof(FieldSystem), "BattleStart", new[] { typeof(GameDataEditor.GDEEnemyQueueData),
                    typeof(string), typeof(bool), typeof(bool), typeof(string), typeof(string), typeof(bool) });
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(start))
                    {
                        instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                        instruction.operand = AccessTools.Method(typeof(SecondBoss), nameof(Start));
                    }
                    yield return instruction;
                }
            }

            private static void Start(FieldSystem field, GameDataEditor.GDEEnemyQueueData queue, string map,
                bool normal, bool cursed, string reward, string preset, bool noGameOver)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner)
                    field.BattleStart(queue, map, normal, cursed, reward, preset, noGameOver);
            }
        }

        [HarmonyPatch(typeof(UI_BloodyMistUp), "Init")]
        private static class CampUpgradeLabel
        {
            private static void Postfix(UI_BloodyMistUp __instance)
            {
                if (MultiplayerDeck_Plugin.IsMultiplayer && !MultiplayerDeck_Plugin.IsLobbyOwner)
                    __instance.BtnText.text = Loc.Text("MD_BloodMistMessage_HostOnly");
            }
        }

        [HarmonyPatch(typeof(UI_BloodyMistUp), "Apply")]
        private static class CampUpgrade
        {
            private static bool Prefix(UI_BloodyMistUp __instance)
            {
                if (!MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner) return true;
                __instance.ESC();
                return false;
            }
        }
    }
}
