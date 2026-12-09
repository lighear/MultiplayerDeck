using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using DarkTonic.MasterAudio;
using GameDataEditor;
using HarmonyLib;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MultiplayerDeck
{
    internal static class AzarPhaseSync
    {
        private const string Barrier = "B_LBossFirst_Phase1EndBarriar";
        private const string LucyCard = "S_LbossFirst_NextPhase_LucyP2";
        private const string ThirdPhase = "B_LBossFirst_Phase3_Main";
        private const string Intro = "Azar_Boss_Theme_Phase1_(Intro)";
        private const string Loop = "Azar_Boss_Theme_Phase1_(loop)";
        private const string Challenge = "Challenge_Loop";
        private static readonly ConditionalWeakTable<EnemyCustom, Sprite> phaseSprites = new ConditionalWeakTable<EnemyCustom, Sprite>();

        private static B_LBossFirst_P Passive(BattleChar enemy) =>
            enemy != null && BattleEvent_LBFirst.MainP?.BChar == enemy && enemy.Info?.KeyData == GDEItemKeys.Enemy_LBossFirst
                ? BattleEvent_LBFirst.MainP : null;

        internal static int Phase(BattleChar enemy) => Passive(enemy)?.Phase ?? 0;

        private static bool EntryMusicPlaying() => SaveManager.NowData.GameOptions.ChangeLastBossBGM
            ? MasterAudio.IsSoundGroupPlaying(Challenge)
            : MasterAudio.IsSoundGroupPlaying(Intro) || MasterAudio.IsSoundGroupPlaying(Loop);

        [HarmonyPatch(typeof(B_LBossFirst_P), nameof(B_LBossFirst_P.BattleStart))]
        private static class EntryMusic
        {
            private static void Postfix(BattleSystem Ins)
            {
                var field = FieldSystem.instance;
                if (EnemyCombatSession.Current == null || field == null) return;
                if (!MasterAudio.SoundGroupExists(Intro) && field.Master3DMap != null)
                {
                    // The four boss tracks live on the story map. Load its audio bank
                    // without starting the map dialogue, camera or save callbacks.
                    var map = AddressableLoadManager.LoadAsyncCompletion<GameObject>(field.Master3DMap, AddressableLoadManager.ManageType.Battle);
                    var bank = map?.GetComponentInChildren<MasterMap_Dialogue>(true)?.LBOssSoundPrefab;
                    var creator = bank?.GetComponentInChildren<DynamicSoundGroupCreator>(true);
                    if (creator != null) Object.Instantiate(creator.gameObject, Ins.transform).SetActive(true);
                }
                if (EntryMusicPlaying()) return;
                string theme = SaveManager.NowData.GameOptions.ChangeLastBossBGM ? Challenge : Intro;
                if (!MasterAudio.SoundGroupExists(theme)) return;
                // The story map normally stops the previous field mix before starting the theme.
                MasterAudio.StopEverything();
                MasterAudio.PlaySound(theme);
            }
        }

        [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.Event))]
        private static class FieldFootsteps
        {
            // The field scene stays loaded underneath this battle.
            private static bool Prefix(Spine.Event e) => e.Data.Name != "FootStep" ||
                !MultiplayerDeck_Plugin.IsMultiplayer || BattleSystem.instance?.MainQueueData?.Key != GDEItemKeys.EnemyQueue_LBossFirst_Queue;
        }

        private static bool IsSecondPhaseHandCard(Skill card) =>
            card.MySkill.KeyID == GDEItemKeys.Skill_S_LBossFirst_DummyCard ||
            card.MySkill.KeyID == GDEItemKeys.Skill_S_LBossFirst_Block;

        internal static AzarPhaseState Capture(BattleChar enemy, DuelProgress duels)
        {
            var passive = Passive(enemy);
            if (passive == null) return null;
            bool barrier = enemy.BuffFind(Barrier, false);
            // The native scene changes Phase before it installs the wings and refills HP.
            int phase = passive.Phase;
            if (phase == 2 && passive.Wing == null && !barrier && !passive.PhaseEnd) phase = 1;
            return new AzarPhaseState {
                Phase = phase, UpFirst = passive.Phase2Upfirst, Barrier = barrier,
                Released = passive.PhaseEnd, Finisher = phase == 3 && BattleEvent_LBFirst.StopBattle,
                ThirdPhaseTurn = duels.ThirdPhaseTurn,
                Duelists = phase == 2 ? duels.Participants() : null,
                DuelTotal = phase == 2 ? duels.Total : 0,
                GuardChoices = phase == 3 ? enemy.Buffs.Where(b => !b.DestroyBuff && IsGuardChoice(b.BuffData.Key))
                    .Select(b => b.BuffData.Key).ToArray() : null
            };
        }

        internal static void Apply(BattleChar enemy, AzarPhaseState state, BattleSystem battle, EnemyCombatSession session)
        {
            var passive = Passive(enemy);
            if (passive == null || enemy.IsDead || state.Phase < 2) return;
            session.Duels.Receive(state, session);
            if (state.ThirdPhaseTurn > 0) session.AzarThirdTurn = state.ThirdPhaseTurn;
            if (passive.Phase == 1)
            {
                battle.StartCoroutine(passive.Phase2Start());
                passive.Talk = 1;
                if (PlayData.TSavedata.NowPlayMode == EPlayMode.StoryMode)
                    ((C_LastBoss)((BattleEnemy)enemy).MyComponent).Phase1AfterDialogue.Activate();
            }
            if (passive.Phase == 2)
            {
                passive.Phase2Upfirst = state.UpFirst;
                if ((state.Barrier || state.Released || state.Phase == 3) && !passive.PhaseEnd && !enemy.BuffFind(Barrier, false))
                {
                    if (passive.Wing != null) Object.Destroy(passive.Wing);
                    enemy.BuffRemove(GDEItemKeys.Buff_B_LBossFirst_Phase2Change, true);
                    enemy.BuffRemove(GDEItemKeys.Buff_B_LBossFirst_P_Blast, true);
                    enemy.BuffRemove(GDEItemKeys.Buff_B_LBossFirst_P_Blast_buff, true);
                    if (state.Barrier) enemy.BuffAdd(Barrier, enemy);
                }
                if (state.Released || state.Phase == 3)
                {
                    enemy.BuffRemove(Barrier, true);
                    passive.PhaseEnd = true;
                    foreach (var card in battle.AllyTeam.Skills.Where(s => s.MySkill.KeyID == LucyCard).ToArray())
                        card.Except();
                    // A slower team may still be resolving the previous turn's Illusion Wave.
                    if (state.Phase == 3 && battle.TurnNum > state.ThirdPhaseTurn) passive.Turn();
                }
            }
            if (passive.Phase == 3 && state.GuardChoices != null)
                foreach (string key in state.GuardChoices)
                    if (IsGuardChoice(key) && !enemy.BuffFind(key, false)) enemy.BuffAdd(key, enemy);
            if (state.Finisher && !BattleEvent_LBFirst.StopBattle && passive.Phase == 3)
            {
                // All guards can die between polls, leaving the client's MainSummon list empty.
                var team = battle.AllyTeam;
                if (!team.Skills.Any(s => s.MySkill.KeyID == GDEItemKeys.Skill_S_LBossFirst_Phase3_LastAttack))
                    team.Add(Skill.TempSkill(GDEItemKeys.Skill_S_LBossFirst_Phase3_LastAttack, team.LucyChar, team), true);
                BattleEvent_LBFirst.StopBattle = true;
                var main = enemy.BuffReturn(ThirdPhase, false);
                if (main != null) main.PlusStat.Vanish = false;
            }
        }

        internal static bool IsGuard(string key) =>
            key == GDEItemKeys.Enemy_LBossFirst_Summons_1 || key == GDEItemKeys.Enemy_LBossFirst_Summons_1_0;

        internal static bool CanSpawn(string key, BattleSystem battle) =>
            !IsGuard(key) || battle.EnemyTeam.AliveChars_Vanish.Any(e => e.BuffFind(ThirdPhase, false));

        [HarmonyPatch(typeof(S_LBossFirst_LucySwordremove), nameof(S_LBossFirst_LucySwordremove.SkillUseSingle))]
        private static class DestroySwords
        {
            private static void Prefix()
            {
                var session = EnemyCombatSession.Current;
                if (session == null || session.IsHost) return;
                foreach (var sword in BattleSystem.instance.EnemyTeam.AliveChars)
                    if (sword.Info.KeyData == GDEItemKeys.Enemy_LBossFirst_Summons_0)
                        session.Report(sword, new EnemyChange { Kind = EnemyChangeKind.AzarDestroySword });
            }
        }

        internal sealed class DuelProgress
        {
            private readonly HashSet<ulong> played = new HashSet<ulong>();
            private readonly HashSet<ulong> resolved = new HashSet<ulong>();
            private int pending;
            internal int Count => played.Count;
            internal int Total { get; private set; }
            internal int ThirdPhaseTurn { get; set; }
            internal bool PlayedLocally => pending > 0 || played.Contains(TogetherManager.currentUser.steamUser.m_SteamID);
            internal ulong[] Participants() => Count > 0 ? played.ToArray() : null;

            internal void Receive(AzarPhaseState state, EnemyCombatSession session)
            {
                played.Clear();
                if (state.Duelists != null) played.UnionWith(state.Duelists);
                Total = state.DuelTotal;
                if (pending > 0 && session.Acknowledged(pending)) pending = 0;
            }

            internal void Play(BattleChar boss, EnemyCombatSession session)
            {
                if (PlayedLocally) return;
                if (session.IsHost) Accept(boss, TogetherManager.currentUser.steamUser.m_SteamID);
                else pending = session.Report(boss, new EnemyChange { Kind = EnemyChangeKind.AzarDuelPlayed });
            }

            internal void Accept(BattleChar boss, ulong player)
            {
                var passive = Passive(boss);
                if (passive?.Phase != 2 || passive.PhaseEnd || !boss.BuffFind(Barrier, false) || !played.Add(player)) return;
                RefreshParticipants();
            }

            internal void Resolve(BattleChar boss, ulong player)
            {
                if (Phase(boss) != 2 || !played.Contains(player) || !resolved.Add(player)) return;
                // Each genuine play still destroys the current Ultimate Illusion Swords.
                foreach (var sword in boss.MyTeam.AliveChars.Where(e => e.Info.KeyData == GDEItemKeys.Enemy_LBossFirst_Summons_0).ToArray())
                    sword.Dead();
            }

            internal void RefreshParticipants()
            {
                if (Count == 0) return;
                var passive = BattleEvent_LBFirst.MainP;
                if (passive == null || passive.Phase != 2 || passive.PhaseEnd) return;
                var players = TogetherManager.players.Where(p => !SharedBattleEnding.PartyLost(p.steamUser.m_SteamID)).ToList();
                played.RemoveWhere(id => !players.Any(p => p.steamUser.m_SteamID == id));
                Total = players.Count;
                if (Total == 0 || Count != Total || !passive.BChar.BuffFind(Barrier, false)) return;
                passive.PhaseEnd = true;
                passive.BChar.BuffRemove(Barrier, true);
            }
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.CastEnqueue))]
        private static class DuelQueued
        {
            // The native card has 99 countdown. Register after the hand and mana have
            // been spent, even if its effect won't resolve until this player's turn ends.
            private static void Postfix(BattleSystem __instance, BattleChar Target)
            {
                if (__instance.SelectedSkill?.MySkill.KeyID != LucyCard || Phase(Target) != 2 || !Target.BuffFind(Barrier, false)) return;
                var session = EnemyCombatSession.Current;
                session?.Duels.Play(Target, session);
            }
        }

        [HarmonyPatch(typeof(S_LbossFirst_NextPhase_Lucy), "SkillUseSingle")]
        private static class LucyRelease
        {
            private static bool Prefix(Skill SkillD, List<BattleChar> Targets)
            {
                var session = EnemyCombatSession.Current;
                if (session == null || SkillD.MySkill.KeyID != LucyCard) return true;
                if (Targets.Count > 0 && Phase(Targets[0]) == 2)
                {
                    var boss = Targets[0];
                    if (boss.BuffFind(Barrier, false)) session.Duels.Play(boss, session);
                    if (session.IsHost) session.Duels.Resolve(boss, TogetherManager.currentUser.steamUser.m_SteamID);
                    else session.Report(boss, new EnemyChange { Kind = EnemyChangeKind.AzarRelease });
                }
                return false;
            }
        }

        [HarmonyPatch]
        private static class DuelHand
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_LBossFirst_Phase1EndBarriar), "BuffOneAwake");
                yield return AccessTools.Method(typeof(B_LBossFirst_Phase1EndBarriar), "Turn");
            }

            private static bool Prefix(B_LBossFirst_Phase1EndBarriar __instance) =>
                Passive(__instance.BChar)?.Phase != 2 || EnemyCombatSession.Current?.Duels.PlayedLocally != true;
        }

        [HarmonyPatch(typeof(S_LbossFirst_NextPhase_Lucy), "TargetSelectExcept")]
        private static class DuelTarget
        {
            private static void Postfix(S_LbossFirst_NextPhase_Lucy __instance, ref bool __result)
            {
                if (__instance.MySkill?.MySkill.KeyID == LucyCard && EnemyCombatSession.Current?.Duels.PlayedLocally == true)
                    __result = true;
            }
        }

        [HarmonyPatch(typeof(B_LBossFirst_P), "HPChange")]
        private static class Health
        {
            private static bool Prefix() => EnemyCombatSession.Current?.IsHost != false;
        }

        [HarmonyPatch(typeof(B_LBossFirst_P), "Turn")]
        private static class ThirdPhaseTurn
        {
            private static bool Prefix(B_LBossFirst_P __instance, out bool __state)
            {
                var session = EnemyCombatSession.Current;
                __state = session != null && __instance.Phase == 2 && __instance.PhaseEnd;
                return session == null || session.IsHost || session.Applying ||
                    (__state && session.AzarThirdTurn > 0 && BattleSystem.instance.TurnNum >= session.AzarThirdTurn);
            }

            private static void Postfix(B_LBossFirst_P __instance, bool __state)
            {
                if (!__state || __instance.Phase != 3) return;
                var session = EnemyCombatSession.Current;
                if (session.IsHost) session.Duels.ThirdPhaseTurn = BattleSystem.instance.TurnNum;
                var hand = BattleSystem.instance.AllyTeam.Skills;
                foreach (var card in hand.Where(IsSecondPhaseHandCard).ToArray())
                {
                    if (card.MyButton != null) card.Except();
                    else hand.Remove(card);
                }
            }
        }

        [HarmonyPatch(typeof(B_LBossFirst_P), "Turn1")]
        private static class TurnCards
        {
            private static bool Prefix(B_LBossFirst_P __instance) =>
                EnemyCombatSession.Current?.IsHost != false ||
                (__instance.Phase != 3 && !(__instance.Phase == 2 && __instance.PhaseEnd));
        }

        [HarmonyPatch(typeof(BattleTeam), nameof(BattleTeam._Add))]
        private static class QueuedSecondPhaseCard
        {
            private static void Postfix(Skill Skill, ref IEnumerator __result)
            {
                if (EnemyCombatSession.Current == null || !IsSecondPhaseHandCard(Skill)) return;
                var passive = BattleEvent_LBFirst.MainP;
                if (passive != null) __result = AddWhileInPhase(passive, __result);
            }

            // Both native grants yield, then enqueue another coroutine that inserts the card.
            // Check when the insertion actually runs, even if the grant was queued in phase two.
            private static IEnumerator AddWhileInPhase(B_LBossFirst_P passive, IEnumerator add)
            {
                try
                {
                    // Deflect also uses _Add to move back into the hand after a paid skill.
                    // It must still protect the current turn after the last duel is queued.
                    if (passive.Phase == 2)
                        while (add.MoveNext()) yield return add.Current;
                }
                finally { (add as IDisposable)?.Dispose(); }
            }
        }

        [HarmonyPatch(typeof(B_LBossFirst_Phase3_Main), "FixedUpdate")]
        private static class LastGuard
        {
            // The host may have spawned another guard this client hasn't received yet.
            private static bool Prefix(B_LBossFirst_Phase3_Main __instance) =>
                EnemyCombatSession.Current?.IsHost != false || BattleEvent_LBFirst.StopBattle ||
                __instance.MainSummon.Count == 0 || __instance.MainSummon.Any(e => !e.IsDead);
        }

        private static bool IsGuardChoice(string key) => key != null && key.EndsWith("_T", StringComparison.Ordinal) &&
            (key.StartsWith("B_LBossFirst_Phase3_Summon_D_", StringComparison.Ordinal) ||
             key.StartsWith("B_LBossFirst_Phase3_Summon_T_", StringComparison.Ordinal));

        [HarmonyPatch(typeof(BattleEnemy), nameof(BattleEnemy.ChangeSprite), typeof(GameObject))]
        private static class PhaseSprite
        {
            private static void Postfix(BattleEnemy __instance, GameObject ob)
            {
                if (MultiplayerDeck_Plugin.IsMultiplayer && __instance.Info.KeyData == GDEItemKeys.Enemy_LBossFirst &&
                    __instance.MyUIObject.custom != null)
                    phaseSprites.Add(__instance.MyUIObject.custom, ob.GetComponent<SpriteRenderer>().sprite);
            }
        }

        [HarmonyPatch(typeof(EnemyCustom), "Start")]
        private static class PhaseSpriteStart
        {
            // ChangeSprite destroys the clone's renderer before Unity runs Start when
            // a phase arrives outside the native coroutine. Keep the rest of Start intact.
            private static Sprite ReadSprite(SpriteRenderer renderer, EnemyCustom model) =>
                renderer == null && phaseSprites.TryGetValue(model, out var sprite) ? sprite : renderer.sprite;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var getSprite = AccessTools.PropertyGetter(typeof(SpriteRenderer), nameof(SpriteRenderer.sprite));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(getSprite))
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return CodeInstruction.Call(typeof(PhaseSpriteStart), nameof(ReadSprite));
                    }
                    else yield return instruction;
                }
            }
        }

        // Guard modifiers are rolled by the host. A downed host takes the first
        // of the native rolled choices without opening a panel for the spectator.
        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.I_OtherSkillSelect))]
        private static class SpectatorGuardChoice
        {
            private static bool Prefix(List<Skill> Skills, SkillButton.SkillClickDel Delegate, ref IEnumerator __result)
            {
                if (!SharedBattleEnding.SittingOut || !(Delegate?.Target is B_LBossFirst_Phase3_Main main) ||
                    Skills.Count == 0 || Skills[0].MySkill.KeyID != GDEItemKeys.Skill_S_LBossFirst_Phase3_SelectBuff) return true;
                foreach (var extension in Skills[0].AllExtendeds)
                    if (extension.TargetBuff != null && extension.TargetBuff.Count > 0)
                        main.BChar.BuffAdd(extension.TargetBuff[0].BuffData.Key, main.BChar);
                __result = Enumerable.Empty<object>().GetEnumerator();
                return false;
            }
        }

        [HarmonyPatch]
        private static class GuardChoice
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(B_LBossFirst_Phase3_Main), "DestroySummon1BuffSelect");
                yield return AccessTools.Method(typeof(B_LBossFirst_Phase3_Main), "TurnEndBuffSelect");
            }

            private static bool Prefix(ref IEnumerator __result)
            {
                if (EnemyCombatSession.Current?.IsHost != false) return true;
                __result = Enumerable.Empty<object>().GetEnumerator();
                return false;
            }
        }
    }
}
