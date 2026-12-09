using System;
using System.Collections.Generic;
using System.Linq;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    internal static class AllyCastSession
    {
        private static string battleId, selection;
        private static BattleSystem battle;
        private static Skill selected, reservedSkill;
        private static Item_SkillBase selectedItem;
        private static BattleChar reservedTarget;
        private static AllyCastMessage outgoing, reservation;
        private static ulong senderId;
        private static bool spentAction;
        private static B_S3_Boss_Pope_P_0 selectedPope;
        private static readonly Dictionary<(ulong, string), (B_S3_Boss_Pope_P_0 buff, int cost)> paidPopeAttacks =
            new Dictionary<(ulong, string), (B_S3_Boss_Pope_P_0, int)>();
        private static float pollAt, retryAt, expiresAt, noticeUntil;
        private static readonly Dictionary<ulong, AllyCastOffer> offers = new Dictionary<ulong, AllyCastOffer>();
        private static readonly Dictionary<ulong, AllyCastTarget[]> previews = new Dictionary<ulong, AllyCastTarget[]>();
        private static readonly Dictionary<(ulong, string), AllyCastMessage> finished = new Dictionary<(ulong, string), AllyCastMessage>();

        internal static bool Locked => (outgoing != null || reservation != null) && battle != null && battle == BattleSystem.instance;
        internal static bool Picking => selected != null &&
            battle != null && battle.TargetSelecting && battle.SelectedSkill == selected;
        internal static bool GroupTarget => Picking && (selected.TargetTypeKey == GameDataEditor.GDEItemKeys.s_targettype_all_ally ||
            selected.TargetTypeKey == GameDataEditor.GDEItemKeys.s_targettype_all);
        internal static bool Rejected => Time.unscaledTime < noticeUntil;
        internal static bool WaitingToCast => outgoing?.Step == AllyCastStep.Prepare;
        private static float failedUntil;
        internal static bool CastFailed => battleId != null && Time.unscaledTime < failedUntil;
        internal static AllyCastTarget[] Targets(ulong player) => previews.TryGetValue(player, out var rows) ? rows : null;
        private static void Send(AllyCastMessage m) => MessageDispatcher.SendTo(m, m.Recipient);
        private static bool Unvoted => !VoteManager.Instance.HasLocalPlayerVotedYes(VoteManager.VoteTheme.TurnEnd);

        private static bool InBattle()
        {
            var id = BattlePartyStatusMessage.CurrentBattle;
            if (id == battleId) return id != null;
            bool restore = Locked && battle == BattleSystem.instance && !battle.ClearEnabled;
            var old = battle;
            outgoing = reservation = null;
            selectedItem = null;
            reservedSkill = selected = null; reservedTarget = null;
            offers.Clear(); previews.Clear(); finished.Clear();
            selectedPope = null; paidPopeAttacks.Clear();
            selection = null; noticeUntil = failedUntil = 0;
            battleId = id;
            battle = id == null ? null : BattleSystem.instance;
            if (restore && old.ActWindow != null) old.ActWindow.On = true;
            return id != null;
        }

        internal static void Tick()
        {
            if (!InBattle()) return;
            float now = Time.unscaledTime;
            if (Locked)
            {
                ulong other = outgoing?.Recipient ?? senderId;
                if (WaitingToCast && (!Picking || Input.GetMouseButtonDown(1)))
                {
                    Send(outgoing.Reply(other, AllyCastStep.Cancel));
                    EndOutgoing(false);
                    noticeUntil = 0;
                }
                else if (!TogetherManager.players.Any(p => p.steamUser.m_SteamID == other))
                {
                    if (outgoing != null)
                    {
                        bool committed = outgoing.Step == AllyCastStep.Commit;
                        if (committed) failedUntil = now + 5f;
                        EndOutgoing(committed);
                    }
                    else { ClearReservation(); if (!battle.ClearEnabled) battle.ActWindow.On = true; }
                }
                else if (now > expiresAt)
                {
                    if (outgoing != null)
                    {
                        bool committed = outgoing.Step == AllyCastStep.Commit;
                        if (committed) failedUntil = now + 5f;
                        else Send(outgoing.Reply(other, AllyCastStep.Cancel));
                        EndOutgoing(committed);
                    }
                    else
                    {
                        var rejected = reservation.Reply(senderId, AllyCastStep.Rejected);
                        finished[(senderId, reservation.Attempt)] = rejected;
                        ClearReservation();
                        if (!battle.ClearEnabled) battle.ActWindow.On = true;
                        Send(rejected);
                    }
                }
                else if (now >= retryAt)
                {
                    retryAt = now + .7f;
                    Send(outgoing ?? reservation.Reply(senderId, AllyCastStep.Ready));
                }
                return;
            }
            var item = AllyCastItem.Selected(battle);
            var card = battle.TargetSelecting && battle.ActWindow.On && !battle.ClearEnabled && !battle.DelayWait &&
                Unvoted && AllyCastOffer.Supports(battle.SelectedSkill) && (item != null || AllyCastExecution.OwnsCard(battle, battle.SelectedSkill))
                ? battle.SelectedSkill : null;
            var pope = ActivePope(card);
            if (selected != card || selectedPope != pope || selectedItem != item)
            {
                selected = card; selectedPope = pope; selectedItem = item; previews.Clear(); pollAt = 0; noticeUntil = 0;
                selection = card == null ? null : Guid.NewGuid().ToString("N");
            }
            if (card == null || now < pollAt) return;
            pollAt = now + 1.25f;
            if (selectedItem != null)
            {
                var heal = card.AllExtendeds.OfType<SkillExtended_ShadowPriest_Thurible>().FirstOrDefault()?.HealNum ?? 0;
                foreach (var peer in ExchangeRecipientPicker.Teammates())
                    Send(new AllyCastMessage { Battle = battleId, Selection = selection, Recipient = peer.steamUser.m_SteamID,
                        Step = AllyCastStep.InspectItem, ItemKey = selectedItem.itemkey, ThuribleHeal = heal });
                return;
            }
            var record = card.CharinfoSkilldata;
            var dto = new SkillNetworkDTO { SkillKey = BattleSyncManager.GetSkillKey(card), MasterKey = card.Master.IsLucy || card.MySkill.User == "Lucy" ? "Lucy" : card.Master.Info.KeyData,
                Seed = record?.Seed ?? 0, ExtendedKey = record?.SKillExtended?.Data?.Key ?? "" };
            foreach (var peer in ExchangeRecipientPicker.Teammates())
                Send(new AllyCastMessage { Battle = battleId, Selection = selection, Recipient = peer.steamUser.m_SteamID,
                    Step = AllyCastStep.Inspect, Card = dto, Basic = card.BasicSkill, Free = card.FreeUse, PopeControlled = pope != null });
        }

        private static B_S3_Boss_Pope_P_0 ActivePope(Skill card)
        {
            if (card == null || !card.TeamAttack) return null;
            foreach (var extension in card.AllExtendeds)
                if (extension is Skill_Extended_B_S3_Boss_Pope_P_0 control && !control.isDestroy && control.MainBuff?.Flag == true)
                    return control.MainBuff;
            return null;
        }

        internal static bool Choose(ulong peer, AllyCastTarget row)
        {
            if (!Picking || Locked || !battle.ActWindow.On || row.CasterSlot == -1 ||
                Targets(peer)?.Any(t => t.Slot == row.Slot && t.Ticket == row.Ticket) != true || !CanPay()) return false;
            outgoing = new AllyCastMessage { Battle = battleId, Selection = selection, Attempt = Guid.NewGuid().ToString("N"),
                Recipient = peer, Step = AllyCastStep.Prepare, Slot = row.Slot, CasterSlot = row.CasterSlot, Ticket = row.Ticket,
                Cost = SelectedCost };
            expiresAt = Time.unscaledTime + 8f;
            retryAt = Time.unscaledTime + .7f;
            battle.ActWindow.On = false;
            Send(outgoing);
            return true;
        }

        private static int SelectedCost => selectedItem != null || selected.FreeUse ? 0 : Mathf.Max(0, selected.AP);

        private static bool CanPay()
        {
            if (SharedBattleEnding.SittingOut || !Picking || battle.ClearEnabled || battle.DelayWait || !Unvoted) return false;
            if (selectedItem != null) return selectedItem == AllyCastItem.Selected(battle);
            var hand = selected?.OriginalSelectSkill ?? selected;
            return selectedPope == ActivePope(selected) && AllyCastExecution.OwnsCard(battle, selected) &&
                !hand.Master.IsDead && !hand.Master.GetStat.Vanish && (!hand.Master.GetStat.Stun || hand.CanUseStun) && !hand.NotAvailable &&
                (selected.FreeUse || selected.AP <= battle.AllyTeam.AP) &&
                hand.AllExtendeds.All(e => e.Terms() && e.ButtonSelectTerms());
        }

        internal static void Receive(ulong peer, AllyCastMessage m)
        {
            if (!InBattle() || m.Battle != battleId) return;
            switch (m.Step)
            {
                case AllyCastStep.InspectItem:
                case AllyCastStep.Inspect:
                    if (m.Step == AllyCastStep.Inspect && string.IsNullOrEmpty(m.Card?.SkillKey)) return;
                    var reply = m.Reply(peer, AllyCastStep.Targets);
                    try
                    {
                        if (!offers.TryGetValue(peer, out var offer) || offer.Selection != m.Selection)
                            offers[peer] = offer = new AllyCastOffer(m);
                        reply.Targets = offer.Describe();
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[AllyCast] Cannot preview {m.ItemKey ?? m.Card?.SkillKey}: {ex.Message}");
                        reply.Targets = Array.Empty<AllyCastTarget>();
                    }
                    Send(reply); return;
                case AllyCastStep.Targets:
                    if (m.Selection == selection && Picking) previews[peer] = m.Targets;
                    return;
                case AllyCastStep.Prepare:
                case AllyCastStep.Cancel:
                case AllyCastStep.Commit:
                    ReceiveRequest(peer, m); return;
                case AllyCastStep.Ready:
                    if (!MatchesOutgoing(peer, m)) { Send(m.Reply(peer, AllyCastStep.Cancel)); return; }
                    if (outgoing.Step == AllyCastStep.Prepare)
                    {
                        if (!CanPay() || outgoing.Cost != SelectedCost)
                        {
                            Send(m.Reply(peer, AllyCastStep.Cancel)); EndOutgoing(false); return;
                        }
                        try
                        {
                            if (selectedItem != null) battle.SkillTargetAdd(); // native item charge, potion limit and use callbacks
                            else spentAction = AllyCastExecution.Pay(battle, selected, outgoing.Cost);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogException(ex);
                            Send(m.Reply(peer, AllyCastStep.Cancel));
                            failedUntil = Time.unscaledTime + 5f;
                            EndOutgoing(true);
                            return;
                        }
                        outgoing.Step = AllyCastStep.Commit;
                        if (selectedPope != null)
                            paidPopeAttacks[(peer, m.Attempt)] = (selectedPope, outgoing.Cost);
                        expiresAt = Time.unscaledTime + 30f;
                    }
                    Send(outgoing); return;
                case AllyCastStep.Busy:
                    if (MatchesOutgoing(peer, m) && WaitingToCast) expiresAt = Time.unscaledTime + 8f;
                    return;
                case AllyCastStep.Done:
                case AllyCastStep.Failed:
                    if (MatchesOutgoing(peer, m) && outgoing.Step == AllyCastStep.Commit)
                    {
                        if (m.Step == AllyCastStep.Failed)
                        {
                            paidPopeAttacks.Remove((peer, m.Attempt));
                            failedUntil = Time.unscaledTime + 5f;
                        }
                        spentAction |= m.ExtraAction;
                        EndOutgoing(true);
                    }
                    return;
                case AllyCastStep.PopeResolved:
                    if (paidPopeAttacks.TryGetValue((peer, m.Attempt), out var paid))
                    {
                        paidPopeAttacks.Remove((peer, m.Attempt));
                        battle.AllyTeam.Draw(paid.cost);
                        paid.buff.Flag = false;
                    }
                    return;
                case AllyCastStep.Rejected:
                    if (MatchesOutgoing(peer, m))
                    {
                        bool committed = outgoing.Step == AllyCastStep.Commit;
                        if (committed)
                        {
                            paidPopeAttacks.Remove((peer, m.Attempt));
                            failedUntil = Time.unscaledTime + 5f;
                        }
                        EndOutgoing(committed);
                    }
                    return;
            }
        }

        private static bool MatchesOutgoing(ulong peer, AllyCastMessage m) =>
            outgoing != null && outgoing.Recipient == peer && outgoing.Attempt == m.Attempt && outgoing.Selection == m.Selection;

        private static void EndOutgoing(bool paid)
        {
            outgoing = null;
            if (paid)
            {
                selected = null; previews.Clear();
                if (!battle.ClearEnabled) battle.StartCoroutine(spentAction ? battle.EnemyTurn(false) : battle.ActAfter());
            }
            else
            {
                noticeUntil = Time.unscaledTime + 3f;
                pollAt = 0;
                if (!battle.ClearEnabled) battle.ActWindow.On = true;
            }
            spentAction = false;
        }

        private static void ReceiveRequest(ulong peer, AllyCastMessage m)
        {
            var key = (peer, m.Attempt);
            if (finished.TryGetValue(key, out var prior)) { Send(prior); return; }
            bool reserved = reservation?.Attempt == m.Attempt && reservation.Selection == m.Selection && senderId == peer;
            if (m.Step == AllyCastStep.Prepare)
            {
                if (!reserved)
                {
                    if (SharedBattleEnding.SittingOut || battle.ClearEnabled || WaitingToCast || !offers.TryGetValue(peer, out var offer) ||
                        offer.Selection != m.Selection)
                    {
                        Send(finished[key] = m.Reply(peer, AllyCastStep.Rejected)); return;
                    }
                    // A yes vote deliberately closes the hand. It can stay closed throughout a remote cast.
                    // Leave an active choice untouched. The sender retries this same unpaid request.
                    if (Locked || ReceiverBusy() || (!battle.ActWindow.On && Unvoted))
                    {
                        Send(m.Reply(peer, AllyCastStep.Busy)); return;
                    }
                    if (!Resolve(offer, m))
                    {
                        Send(finished[key] = m.Reply(peer, AllyCastStep.Rejected)); return;
                    }
                    reservation = m; senderId = peer; retryAt = Time.unscaledTime + .7f;
                    expiresAt = Time.unscaledTime + 30f;
                    battle.ActWindow.On = false;
                }
                Send(m.Reply(peer, AllyCastStep.Ready)); return;
            }
            if (m.Step == AllyCastStep.Cancel)
            {
                finished[key] = m.Reply(peer, AllyCastStep.Rejected);
                if (reserved) { ClearReservation(); battle.ActWindow.On = true; }
                return;
            }
            if (!reserved) return;
            if (!battle.ClearEnabled && ReceiverBusy()) return; // Commit is retried if a native prompt opened after Ready.
            var result = m.Reply(peer, AllyCastStep.Done);
            finished[key] = result; // claim the attempt before any script or callback runs
            var skill = reservedSkill;
            var target = reservedTarget;
            int cost = reservation.Cost;
            ClearReservation();
            try
            {
                if (battle.ClearEnabled || skill.Master.IsDead || target == null || !BattleSystem.IsSelect(target, skill))
                {
                    result.Step = AllyCastStep.Failed;
                    if (!battle.ClearEnabled) battle.ActWindow.On = true;
                    return;
                }
                var caster = skill.Master.IsLucy ? "Lucy" : skill.Master.Info.KeyData;
                var controlled = skill.AllExtendeds.OfType<RemotePopeAttack>().FirstOrDefault();
                if (controlled != null) controlled.Resolution = m.Reply(peer, AllyCastStep.PopeResolved);
                Debug.Log($"[AllyCast] {m.Attempt} {BattleSyncManager.GetSkillKey(skill)} caster={caster} target={target.Info.KeyData}");
                result.ExtraAction = AllyCastExecution.Cast(battle, skill, target, cost);
            }
            catch (Exception ex) { result.Step = AllyCastStep.Failed; Debug.LogException(ex); }
            finally { Send(result); }
        }

        private static bool ReceiverBusy()
        {
            // Unity may retain the managed reference after destroying the native window.
            var window = UIManager.NowActiveUI;
            return battle.DelayWait || battle.ListWait || battle.TargetSelecting || battle.EnemyCheck || battle.ActWindow.Cast ||
                battle.ActWindow.TurnEndFlag || (window != null && window.isActiveAndEnabled) || battle.Particles.Count != 0;
        }

        private static bool Resolve(AllyCastOffer offer, AllyCastMessage request)
        {
            try { return offer.Resolve(request, out reservedSkill, out reservedTarget); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                reservedSkill = null; reservedTarget = null;
                return false;
            }
        }

        private static void ClearReservation() { reservation = null; reservedTarget = null; reservedSkill = null; }
    }
}
