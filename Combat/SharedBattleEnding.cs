using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using Ending = BattleSystem.BattleEndType;

namespace MultiplayerDeck
{
    [HarmonyPatch(typeof(BattleSystem), "StepStartEndBattle")]
    internal static class SharedBattleEnding
    {
        private static readonly Dictionary<ulong, Ending> reports = new Dictionary<ulong, Ending>();
        private static readonly HashSet<ulong> confirmed = new HashSet<ulong>();
        private static BattleSystem battle;
        private static ILobby lobby;
        private static string id;
        private static Ending? local, decision;
        private static bool released, dispatching;
        private static float nextSend;
        private static float nextWaitLog;

        internal static bool VictoryCommitted(BattleSystem instance) =>
            instance != null && instance == battle && released && decision == Ending.ClearBattle;

        internal static bool Coordinates(BattleSystem instance) =>
            battle == instance && lobby != null && lobby == TogetherManager.ActiveLobby;

        internal static bool ClearedLocally(BattleSystem instance) =>
            battle == instance && local == Ending.ClearBattle;

        internal static void Initialize(BattleSystem instance, string session)
        {
            battle = instance;
            lobby = TogetherManager.ActiveLobby;
            id = session;
            local = decision = null;
            released = false;
            reports.Clear();
            confirmed.Clear();
            nextSend = 0;
        }

        private static bool Prefix(BattleSystem __instance, Ending __0, ref IEnumerator __result)
        {
            if (battle != __instance || lobby == null || lobby != TogetherManager.ActiveLobby || dispatching) return true;
            if (released) { __result = Wait(); return false; }
            local = __0;
            nextSend = 0;
            __result = Wait();
            return false;
        }

        private static IEnumerator Wait() { yield break; }

        internal static void Receive(RemotePlayer player, BattleEndingMessage message)
        {
            if (lobby == null || TogetherManager.ActiveLobby != lobby || message.Battle != id || player == null ||
                !TogetherManager.players.Any(p => p.IsUser(player.steamUser))) return;
            if (lobby.IsOwner())
            {
                if (message.Confirmed) confirmed.Add(player.steamUser.m_SteamID);
                else if (!message.Final) reports[player.steamUser.m_SteamID] = message.Ending;
            }
            else if (message.Final && player.IsUser(lobby.ownerID))
            {
                decision = message.Ending;
                Send(true);
                Release();
            }
        }

        internal static void Tick()
        {
            if (lobby == null) return;
            if (TogetherManager.ActiveLobby != lobby)
            {
                if (!released && local.HasValue) { decision = local; Release(); }
                lobby = null;
                return;
            }
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + 0.65f;
            if (VictoryCommitted(battle))
            {
                battle.BattleWaitList.RemoveAll(wait => wait == null);
                battle.G_Particle.RemoveAll(particle => particle == null);
                if (Time.unscaledTime >= nextWaitLog)
                {
                    nextWaitLog = Time.unscaledTime + 10f;
                    var stop = GameObject.FindGameObjectWithTag("BattleStop");
                    Debug.Log("[BattleEnding] Resolving " + id + " ending=" + battle.BattleEndBool + " particles=" + battle.Particles.Count +
                        " listWait=" + battle.ListWait + " delayWait=" + battle.DelayWait + " battleWait=" +
                        battle.BattleWaitList.Count + " effects=" + battle.EffectDelays.Count + " dialogue=" + UIManager.GetIsdialogue +
                        " stop=" + (stop == null ? "-" : stop.name) + " timeScale=" + Time.timeScale);
                }
            }
            if (!lobby.IsOwner())
            {
                if (local.HasValue && !released) Send(false);
                return;
            }
            if (local.HasValue) reports[lobby.ownerID.m_SteamID] = local.Value;
            if (!decision.HasValue)
            {
                var votes = TogetherManager.players.Where(p => reports.ContainsKey(p.steamUser.m_SteamID))
                    .Select(p => reports[p.steamUser.m_SteamID]).ToList();
                if (votes.Contains(Ending.LoseBattle)) decision = Ending.LoseBattle;
                else if (votes.Contains(Ending.LoseBattle_NoOver)) decision = Ending.LoseBattle_NoOver;
                else if (local.HasValue && votes.Count == TogetherManager.players.Count) decision = Ending.ClearBattle;
            }
            if (!decision.HasValue) return;
            if (TogetherManager.players.Any(p => !p.IsUser(lobby.ownerID) && !confirmed.Contains(p.steamUser.m_SteamID)))
                Send(false);
            Release();
        }

        [HarmonyPatch(typeof(BattleSystem), nameof(BattleSystem.BattleEnd))]
        private static class ReturningToField
        {
            private static void Prefix(BattleSystem __instance)
            {
                if (VictoryCommitted(__instance)) Debug.Log("[BattleEnding] Returning to field in " + id);
            }
        }

        [HarmonyPatch(typeof(BattleSystem), "Update")]
        private static class DefeatedPartyUpdate
        {
            // GameEnd clears party references while the defeat screen is loading.
            private static bool Prefix(BattleSystem __instance) =>
                battle != __instance || !released || decision != Ending.LoseBattle;
        }

        private static void Send(bool ack)
        {
            MessageDispatcher.Send(new BattleEndingMessage { Battle = id, Confirmed = ack,
                Final = lobby.IsOwner(), Ending = decision ?? local.Value });
        }

        private static void Release()
        {
            if (released || battle == null) return;
            released = true;
            nextWaitLog = Time.unscaledTime + 6f;
            Debug.Log("[BattleEnding] Applying " + decision.Value + " in " + id);
            VoteManager.Instance.AbortVote(VoteManager.VoteTheme.TurnEnd);
            BountyBattle.Finish(battle);
            battle.ClearEnabled = true;
            if (decision.Value == Ending.LoseBattle) battle.StopAllCoroutines();
            dispatching = true;
            try { battle.StartCoroutine(battle.StepStartEndBattle(decision.Value)); }
            finally { dispatching = false; }
        }
    }
}
