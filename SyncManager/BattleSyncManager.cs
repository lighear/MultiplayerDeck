using GameDataEditor;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MultiplayerDeck
{
    public class BattleSyncManager
    {
        private static BattleSyncManager _instance;
        public static BattleSyncManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new BattleSyncManager();
                }
                return _instance;
            }
        }

        private SharedPiles observed;
        private int version, nextEdit, nextDraw;
        private float retryEditAt, retryDrawAt;
        private readonly Queue<SharedPileEditMessage> edits = new Queue<SharedPileEditMessage>();
        private sealed class PendingDraw
        {
            internal SharedDrawRequestMessage Request;
            internal bool Received;
            internal Skill Card;
            internal Skill Offered;
        }
        private readonly Queue<PendingDraw> draws = new Queue<PendingDraw>();
        private readonly Dictionary<ulong,int> accepted = new Dictionary<ulong,int>();
        private readonly Dictionary<ulong,int> peerDrawTurns = new Dictionary<ulong,int>();
        private int localDrawTurn, sharedDrawTurn;
        internal bool WaitingForTurnDraws => SharedPilesActive && localDrawTurn == BattleSystem.instance.TurnNum &&
            localDrawTurn > sharedDrawTurn;
        private readonly Dictionary<ulong,SharedDrawResultMessage> lastDraw = new Dictionary<ulong,SharedDrawResultMessage>();
        private readonly Queue<(ulong,SharedDrawRequestMessage)> allocations = new Queue<(ulong,SharedDrawRequestMessage)>();
        private readonly HashSet<ulong> allocating = new HashSet<ulong>();
        private bool dealing;
        public readonly BattleStartDeckManager battleStartDeckManager = new BattleStartDeckManager();
        private string BattleId => battleStartDeckManager.BattleId;
        internal bool SharedPilesActive => InBattle(BattleId);
        private static BattleTeam Team => BattleSystem.instance.AllyTeam;

        public void Initialize()
        {
            version = nextEdit = nextDraw = 0;
            retryEditAt = retryDrawAt = 0;
            observed = null;
            localDrawTurn = sharedDrawTurn = 0;
            peerDrawTurns.Clear();
            edits.Clear(); draws.Clear(); accepted.Clear(); lastDraw.Clear();
            allocations.Clear(); allocating.Clear(); dealing = false;
            battleStartDeckManager.Initialize();
        }

        internal void ApplyOpeningDeck(List<Skill> skills)
        {
            Team.Skills_Deck.Clear();
            Team.Skills_Deck.AddRange(skills);
            observed = SharedPiles.Capture(Team);
        }

        private bool InBattle(string id) => battleStartDeckManager.Combined && battleStartDeckManager.Active && battleStartDeckManager.deckReceived &&
            id == BattleId && !string.IsNullOrEmpty(id) && !SharedBattleEnding.VictoryCommitted(BattleSystem.instance);

        public void Tick()
        {
            if (!InBattle(BattleId)) return;
            ObserveChanges();
            if (MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                if (!dealing && allocations.Count > 0)
                {
                    dealing = true;
                    var job = allocations.Dequeue();
                    BattleSystem.instance.StartCoroutine(AllocateDraw(job.Item1, job.Item2));
                }
                if (localDrawTurn > sharedDrawTurn && TogetherManager.players.All(p =>
                    !battleStartDeckManager.HasContribution(p.steamUser.m_SteamID) ||
                    (peerDrawTurns.TryGetValue(p.steamUser.m_SteamID, out int turn) && turn >= localDrawTurn)))
                {
                    sharedDrawTurn = localDrawTurn;
                    version++;
                    Publish();
                }
                return;
            }
            float now = Time.unscaledTime;
            if (now >= retryEditAt)
            {
                retryEditAt = now + (edits.Count > 0 ? 0.5f : 2f);
                MessageDispatcher.Send(edits.Count > 0 ? edits.Peek() :
                    new SharedPileEditMessage { Battle = BattleId, Version = version, DrawnThrough = localDrawTurn });
            }
            if (edits.Count == 0 && draws.Count > 0 && now >= retryDrawAt)
            {
                retryDrawAt = now + 0.5f;
                MessageDispatcher.Send(draws.Peek().Request);
            }
        }

        private void ObserveChanges()
        {
            if (observed != null && observed.Matches(Team)) return;
            var current = SharedPiles.Capture(Team);
            if (!current.Valid) return;
            if (MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                observed = current;
                version++;
                Publish();
            }
            else
            {
                edits.Enqueue(new SharedPileEditMessage { Battle = BattleId, Sequence = ++nextEdit,
                    Version = version, Before = observed, After = current });
                if (edits.Count == 1) retryEditAt = 0;
                observed = current;
            }
        }

        internal void FinishTurnDraws()
        {
            if (!SharedPilesActive) return;
            localDrawTurn = BattleSystem.instance.TurnNum;
            retryEditAt = 0;
        }

        private void Publish() => MessageDispatcher.Send(new SharedPileStateMessage {
            Battle = BattleId, Version = version, Piles = observed, Accepted = accepted, DrawnThrough = sharedDrawTurn });

        internal void ReceiveEdit(RemotePlayer player, SharedPileEditMessage edit)
        {
            if (!InBattle(edit.Battle) || !MultiplayerDeck_Plugin.IsLobbyOwner || player == null) return;
            ObserveChanges();
            ulong id = player.steamUser.m_SteamID;
            accepted.TryGetValue(id, out int ack);
            if (edit.Sequence == ack + 1 && edit.Before.Valid && edit.After.Valid)
            {
                var result = observed.Merge(edit.Before, edit.After);
                if (!result.Same(observed) && !result.Apply(Team)) return;
                observed = result;
                accepted[id] = edit.Sequence;
                version++;
            }
            else if (edit.Sequence == 0)
            {
                peerDrawTurns.TryGetValue(id, out int previous);
                if (edit.DrawnThrough > previous) peerDrawTurns[id] = edit.DrawnThrough;
                if (edit.Version == version) return;
            }
            Publish();
        }

        internal void ReceivePiles(RemotePlayer player, SharedPileStateMessage state)
        {
            if (!InBattle(state.Battle) || MultiplayerDeck_Plugin.IsLobbyOwner || player == null ||
                !player.IsUser(TogetherManager.ActiveLobby.ownerID) || state.Version <= version || !state.Piles.Valid) return;
            ObserveChanges();
            state.Accepted.TryGetValue(TogetherManager.currentUser.steamUser.m_SteamID, out int ack);
            var result = state.Piles;
            foreach (var edit in edits)
                if (edit.Sequence > ack) result = result.Merge(edit.Before, edit.After);
            if (!result.Same(observed) && !result.Apply(Team)) return;
            while (edits.Count > 0 && edits.Peek().Sequence <= ack) { edits.Dequeue(); retryEditAt = 0; }
            observed = result;
            version = state.Version;
            sharedDrawTurn = state.DrawnThrough;
        }

        internal IEnumerator DrawFromHost(BattleTeam.DrawInput input)
        {
            var battle = BattleSystem.instance;
            var pending = QueueDraw(null);
            while (!pending.Received && InBattle(pending.Request.Battle)) yield return null;
            if (!InBattle(pending.Request.Battle)) yield break;
            if (pending.Card == null)
            {
                foreach (var listener in battle.IReturn<IP_CantDrawAfter>())
                    if (listener != null) yield return battle.StartCoroutine(listener.AfterCantDraw(true));
                yield break;
            }

            var team = battle.AllyTeam;
            team.LastDraw = pending.Card;
            yield return battle.StartCoroutine(team._Add(pending.Card, NotDraw: false));
            team.DeckDrawAni();
            input?.Invoke(pending.Card);
        }

        private PendingDraw QueueDraw(Skill selected)
        {
            var pending = new PendingDraw { Offered = selected, Request = new SharedDrawRequestMessage {
                Battle = BattleId, Sequence = ++nextDraw, Selected = SkillSerializer.SkillToDTO(selected) } };
            draws.Enqueue(pending);
            if (draws.Count == 1) retryDrawAt = 0;
            return pending;
        }

        private static Skill TakeOfferedCard(SkillNetworkDTO selected)
        {
            var card = Team.Skills_Deck.FirstOrDefault(s => SkillSerializer.Matches(s, selected));
            if (card != null) Team.Skills_Deck.Remove(card);
            return card;
        }

        internal IEnumerator ClaimProphecy(Skill selected, Action<bool> done)
        {
            var dto = SkillSerializer.SkillToDTO(selected);
            if (MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                bool found = TakeOfferedCard(dto) != null;
                ObserveChanges();
                done(found);
                yield break;
            }
            var pending = QueueDraw(selected);
            while (!pending.Received && InBattle(pending.Request.Battle)) yield return null;
            if (InBattle(pending.Request.Battle)) done(pending.Card != null);
        }

        internal void ReceiveDrawRequest(RemotePlayer player, SharedDrawRequestMessage request)
        {
            if (!InBattle(request.Battle) || !MultiplayerDeck_Plugin.IsLobbyOwner || player == null) return;
            ulong id = player.steamUser.m_SteamID;
            lastDraw.TryGetValue(id, out var previous);
            if (previous?.Sequence == request.Sequence) { MessageDispatcher.Send(previous); return; }
            if (request.Sequence != (previous?.Sequence ?? 0) + 1 || !allocating.Add(id)) return;
            allocations.Enqueue((id, request));
        }

        private IEnumerator AllocateDraw(ulong id, SharedDrawRequestMessage request)
        {
            var battle = BattleSystem.instance;
            var team = Team;
            var cards = new List<SkillNetworkDTO>();
            try
            {
                if (request.Selected == null) yield return battle.StartCoroutine(team.DrawCheck());
                if (!InBattle(request.Battle)) yield break;
                if (request.Selected != null)
                {
                    if (TakeOfferedCard(request.Selected) != null) cards.Add(request.Selected);
                }
                else if (team.Skills_Deck.Count > 0)
                {
                    var card = SkillSerializer.SkillToDTO(team.Skills_Deck[0]);
                    if (card == null) yield break;
                    cards.Add(card);
                    team.Skills_Deck.RemoveAt(0);
                }
                ObserveChanges();
                var result = new SharedDrawResultMessage { Battle = request.Battle, TargetPlayerId = id,
                    Sequence = request.Sequence, Version = version, Cards = cards };
                lastDraw[id] = result;
                MessageDispatcher.Send(result);
            }
            finally
            {
                if (request.Battle == BattleId) { allocating.Remove(id); dealing = false; }
            }
        }

        internal void ReceiveDrawResult(RemotePlayer player, SharedDrawResultMessage result)
        {
            if (!InBattle(result.Battle) || player == null || !player.IsUser(TogetherManager.ActiveLobby.ownerID) ||
                result.TargetPlayerId != TogetherManager.currentUser.steamUser.m_SteamID ||
                draws.Count == 0 || result.Sequence != draws.Peek().Request.Sequence || result.Cards.Count > 1 ||
                result.Version > version) return;
            var offered = draws.Peek().Offered;
            if (offered != null && result.Cards.Count > 0 && !SkillSerializer.Matches(offered, result.Cards[0])) return;
            var card = result.Cards.Count > 0 ? offered ?? SkillSerializer.CreateSkillFromDTO(result.Cards[0]) : null;
            if (card == null && result.Cards.Count > 0) return;
            var pending = draws.Dequeue();
            pending.Card = card;
            pending.Received = true;
            retryDrawAt = 0;
        }

        private IEnumerator AddDrawnSkills(List<Skill> cards)
        {
            var battle = BattleSystem.instance;
            foreach (var skill in cards)
            {
                yield return battle.StartCoroutine(battle.AllyTeam._Add(skill, NotDraw: false));
                battle.AllyTeam.DeckDrawAni();
            }
        }

        internal static Skill FindTargetMarkCard() => Team.Skills_UsedDeck.Concat(Team.Skills_Deck)
            .FirstOrDefault(s => GetSkillKey(s) == GDEItemKeys.Skill_S_SilverStein_13);

        internal TargetMarkDraw TakeTargetMarkCard(ulong recipient, int ticket)
        {
            var card = FindTargetMarkCard();
            var dto = SkillSerializer.SkillToDTO(card);
            if (dto == null) return null;
            if (!Team.Skills_UsedDeck.Remove(card)) Team.Skills_Deck.Remove(card);
            ObserveChanges();
            return new TargetMarkDraw { Recipient = recipient, Ticket = ticket, Card = dto };
        }

        internal void ReceiveTargetMarkCard(TargetMarkDraw draw, bool mine)
        {
            var card = mine ? SkillSerializer.CreateSkillFromDTO(draw.Card) : null;
            if (card != null) BattleSystem.instance.StartCoroutine(AddDrawnSkills(new List<Skill> { card }));
        }

        public void ReceiveExchangedSkill(Skill skill)
        {
            if (BattleSystem.instance == null || skill == null)
            {
                return;
            }
            BattleSystem.instance.AllyTeam.Add(skill, true);
        }

        public void ApplyRemoteSkillName(string skillName)
        {
            if (BattleSystem.instance != null && !string.IsNullOrEmpty(skillName))
            {
                BattleChar.SkillNameOutOrigin(BattleSystem.instance, skillName, true);
            }
        }

        public static string GetSkillKey(Skill skill)
        {
            if (skill == null || skill.MySkill == null)
            {
                return string.Empty;
            }

            return string.IsNullOrEmpty(skill.MySkill.KeyID) ? skill.MySkill.Key : skill.MySkill.KeyID;
        }

        public static ulong RandomOtherPlayerId()
        {
            if (TogetherManager.currentUser == null)
            {
                return default;
            }

            List<RemotePlayer> others = new List<RemotePlayer>();
            foreach (RemotePlayer player in TogetherManager.players)
            {
                if (!player.IsUser(TogetherManager.currentUser.steamUser))
                {
                    others.Add(player);
                }
            }

            if (others.Count == 0)
            {
                return default;
            }

            return others[UnityEngine.Random.Range(0, others.Count)].steamUser.m_SteamID;
        }
    }
}
