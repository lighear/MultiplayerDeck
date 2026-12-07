using System;
using System.Collections.Generic;
using System.Linq;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;

namespace MultiplayerDeck
{
    public class BattleStartDeckManager
    {
        private readonly Dictionary<ulong, BattleStartDeckMessage> contributions = new Dictionary<ulong, BattleStartDeckMessage>();
        private readonly HashSet<ulong> ready = new HashSet<ulong>();
        private List<SkillNetworkDTO> personal, combined;
        internal bool Combined { get; private set; }
        internal bool HigherEnemyHealth { get; private set; }
        internal bool Prepared { get; private set; }
        private BloodMistMessage openingMist;
        internal BarrelRelics Barrels { get; private set; }
        private string popcornMap;
        private BattleSystem battle;
        private ILobby lobby;
        private string client, host;
        private float nextPoll;
        private float nextWaitLog;
        public bool deckReceived { get; private set; }
        internal string BattleId => host;
        internal bool HasContribution(ulong id) => contributions.ContainsKey(id);
        internal bool Active => battle != null && battle == BattleSystem.instance && lobby != null && lobby == TogetherManager.ActiveLobby;
        internal bool Waiting => Active && !deckReceived;
        private int reportedEntered;
        internal int Entered => lobby.IsOwner() ? 1 + contributions.Count : reportedEntered;
        internal int Expected => lobby.GetMemberCount();
        private string Queue => battle.MainQueueData?.Key ?? "";

        internal string WaitingDetails()
        {
            var lines = new List<string>();
            foreach (var player in TogetherManager.players)
            {
                if (player.IsUser(TogetherManager.currentUser.steamUser)) continue;
                ulong id = player.steamUser.m_SteamID;
                if (lobby.IsOwner() && HasContribution(id))
                {
                    if (Prepared && !ready.Contains(id))
                        lines.Add(Loc.Format("MD_Entry_Player", player.userName, Loc.Text("MD_Entry_Sync")));
                    continue;
                }
                var status = RoomPresence.Recent(id);
                string reason = status?.Reason ?? "Unknown";
                if (reason == "Battle" && status.Queue == Queue &&
                    (string.IsNullOrEmpty(status.Battle) || string.IsNullOrEmpty(host) || status.Battle == host))
                {
                    if (!lobby.IsOwner()) continue;
                    reason = "Sync";
                }
                lines.Add(Loc.Format("MD_Entry_Player", player.userName, Loc.Text("MD_Entry_" + reason)));
            }
            return lines.Count == 0 ? Loc.Text("MD_Entry_Sync") : string.Join("\n", lines);
        }

        public void Initialize()
        {
            battle = BattleSystem.instance;
            lobby = TogetherManager.ActiveLobby;
            client = Guid.NewGuid().ToString("N");
            SharedItemEffects.Reset();
            host = lobby.IsOwner() ? client : "";
            Combined = lobby.IsOwner() && MultiplayerDeck_Plugin.Setting("DeckCombine");
            HigherEnemyHealth = lobby.IsOwner() && MultiplayerDeck_Plugin.Setting("HigherEnemyHealth");
            personal = null;
            contributions.Clear();
            reportedEntered = 1;
            ready.Clear();
            Prepared = false;
            Barrels = BarrelRelics.None;
            combined = null;
            openingMist = lobby.IsOwner() ? BloodMistMessage.Capture() : null;
            popcornMap = null;
            deckReceived = false;
            nextPoll = 0;
            nextWaitLog = Time.unscaledTime + 8f;
        }

        public void Poll()
        {
            if (!Waiting || Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            int expected = lobby.GetMemberCount();
            if (lobby is SteamLobby && TogetherManager.players.Count != expected)
                TogetherManager.players = lobby.GetLobbyMembers();
            if (Time.unscaledTime >= nextWaitLog)
            {
                nextWaitLog = Time.unscaledTime + 10f;
                Debug.Log($"[DeckSync] Waiting: queue={Queue} owner={lobby.IsOwner()} roster={TogetherManager.players.Count}/{expected} contributions={contributions.Count} prepared={Prepared} ready={ready.Count} battle={host}");
            }
            if (expected < 1 || TogetherManager.players.Count != expected) return;
            FieldBattleLaunch.Retry(Queue);
            if (!lobby.IsOwner())
            {
                if (host.Length > 0) Contribute();
                return;
            }

            var peers = TogetherManager.players.Where(p => !p.IsUser(lobby.ownerID)).ToList();
            if (!Prepared && peers.Any(p => !contributions.ContainsKey(p.steamUser.m_SteamID)))
            {
                MessageDispatcher.Send(new RequestForBattleStartDeckMessage { Battle = host, Queue = Queue, Combined = Combined,
                    Entered = Entered, HigherEnemyHealth = HigherEnemyHealth });
                return;
            }
            if (!Prepared)
            {
                Barrels = SharedBarrels.Equipped();
                foreach (var peer in peers) Barrels |= contributions[peer.steamUser.m_SteamID].Barrels;
                var map = PlayData.TSavedata.NowStageMapKey;
                if (!string.IsNullOrEmpty(map) && (SharedBossEvents.HasPopcorn || peers.Any(p => contributions[p.steamUser.m_SteamID].PopcornMap == map)))
                {
                    popcornMap = map;
                    SharedBossEvents.PreparePopcorn();
                }
                if (Combined)
                    combined = BattleTeam.Shuffle(PersonalDeck().Concat(peers.SelectMany(p => contributions[p.steamUser.m_SteamID].DeckDto)).ToList());
                if (!Apply(combined)) return;
            }
            var participants = peers.Where(p => contributions.ContainsKey(p.steamUser.m_SteamID)).ToList();
            if (participants.All(p => ready.Contains(p.steamUser.m_SteamID))) Release();
            foreach (var peer in participants)
                if (deckReceived || !ready.Contains(peer.steamUser.m_SteamID)) Reply(contributions[peer.steamUser.m_SteamID].Client);
        }

        internal void Request(RemotePlayer sender, string battleId, string queue, bool merge, int entered, bool higherEnemyHealth)
        {
            if (!Waiting || lobby.IsOwner() || sender == null || !sender.IsUser(lobby.ownerID) || queue != Queue ||
                !Guid.TryParseExact(battleId, "N", out _)) return;
            if (Prepared && host != battleId) return;
            reportedEntered = Math.Max(reportedEntered, Math.Min(Expected, Math.Max(2, entered)));
            Combined = merge;
            HigherEnemyHealth = higherEnemyHealth;
            host = battleId;
            Contribute();
        }

        private List<SkillNetworkDTO> PersonalDeck()
        {
            if (personal != null) return personal;
            personal = new List<SkillNetworkDTO>();
            foreach (var card in battle.AllyTeam.Skills_Deck)
            {
                var dto = SkillSerializer.CaptureOpeningCard(card);
                if (dto == null) continue;
                dto.InInitialDeck = card.CharinfoSkilldata != null && battle.BattleInitialSkillsData.Contains(card.CharinfoSkilldata);
                personal.Add(dto);
            }
            return personal;
        }

        private void Contribute() => MessageDispatcher.Send(new BattleStartDeckMessage {
            Battle = host, Client = client, Phase = Prepared ? OpeningDeckPhase.Prepared : OpeningDeckPhase.Contribution, DeckDto = Combined ? PersonalDeck() : null,
            PopcornMap = SharedBossEvents.HasPopcorn ? PlayData.TSavedata.NowStageMapKey : null,
            Barrels = SharedBarrels.Equipped()
        });

        internal void Receive(RemotePlayer sender, BattleStartDeckMessage message)
        {
            if (lobby == null || lobby != TogetherManager.ActiveLobby || sender == null || message.Battle != host) return;
            if (!Active)
            {
                if (lobby.IsOwner() && deckReceived && message.Phase == OpeningDeckPhase.Prepared &&
                    contributions.TryGetValue(sender.steamUser.m_SteamID, out var previous) && previous.Client == message.Client)
                    Reply(message.Client);
                return;
            }
            if (!lobby.IsOwner())
            {
                if (deckReceived || message.Client != client || !sender.IsUser(lobby.ownerID)) return;
                if (message.Phase == OpeningDeckPhase.Prepare)
                {
                    reportedEntered = Expected;
                    if (!Prepared)
                    {
                        Barrels = message.Barrels;
                        message.Mist.Apply(true);
                        if (!string.IsNullOrEmpty(message.PopcornMap) && message.PopcornMap == PlayData.TSavedata.NowStageMapKey)
                            SharedBossEvents.PreparePopcorn();
                        if (!Apply(message.DeckDto)) return;
                    }
                    Contribute();
                }
                else if (message.Phase == OpeningDeckPhase.Release && Prepared) Release();
                return;
            }
            if (!Guid.TryParseExact(message.Client, "N", out _) ||
                !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            ulong id = sender.steamUser.m_SteamID;
            if (!Prepared && message.Phase == OpeningDeckPhase.Contribution) contributions[id] = message;
            if (!Prepared || !contributions.TryGetValue(id, out var original) || original.Client != message.Client) return;
            if (message.Phase == OpeningDeckPhase.Prepared) ready.Add(id);
            if (deckReceived || message.Phase == OpeningDeckPhase.Contribution) Reply(message.Client);
        }

        private void Reply(string recipient) => MessageDispatcher.Send(new BattleStartDeckMessage {
            Battle = host, Client = recipient, Phase = deckReceived ? OpeningDeckPhase.Release : OpeningDeckPhase.Prepare,
            DeckDto = combined, Mist = openingMist, PopcornMap = popcornMap, Barrels = Barrels
        });

        private void Release()
        {
            SharedBattleEnding.Initialize(battle, host);
            deckReceived = true;
            Debug.Log("[DeckSync] All opening decks prepared: " + host);
        }

        private bool Apply(List<SkillNetworkDTO> deck)
        {
            if (!Combined)
            {
                PersonalDeck(); // Independent decks can still exchange cards.
                Prepared = true;
                return true;
            }
            var skills = deck.Select(SkillSerializer.CreateOpeningSkill).ToList();
            if (skills.Any(s => s == null))
            {
                Debug.LogError("[DeckSync] Cannot reconstruct a shared card. Check that all players have the same mods.");
                return false;
            }
            for (int i = 0; i < deck.Count; i++)
                if (deck[i].InInitialDeck) battle.BattleInitialSkillsData.Add(skills[i].CharinfoSkilldata);
            BattleSyncManager.Instance.ApplyOpeningDeck(skills);
            Prepared = true;
            Debug.Log("[DeckSync] Shared opening deck ready: " + skills.Count);
            return true;
        }
    }
}
