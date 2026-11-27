using GameDataEditor;
using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Services.Description;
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

        private int lastDeckHash;
        private int lastUsedHash;
        private int lastAppliedDeckVersion;
        private int lastAppliedUsedDeckVersion;
        private HashSet<int> appliedDrawResultVersions = new HashSet<int>();
        public int deckStateVersion;
        public bool deckSyncing;
        public bool drawResultApplying;
        public BattleStartDeckManager battleStartDeckManager = new BattleStartDeckManager();

        public void Tick()
        {
            if (BattleSystem.instance == null)
            {
                return;
            }
            if (battleStartDeckManager.Active && battleStartDeckManager.deckReceived)
            {
                SendDeckStateWhenChanged();
                SendDeckMutationReportWhenChanged();
            }
        }

        public void Initialize()
        {
            lastDeckHash = 0;
            lastUsedHash = 0;
            lastAppliedDeckVersion = 0;
            lastAppliedUsedDeckVersion = 0;
            appliedDrawResultVersions.Clear();
            deckStateVersion = 0;
            deckSyncing = false;
            drawResultApplying = false;
            battleStartDeckManager.Initialize();
        }

        public void ApplyDeckState(bool usedDeck, List<Skill> newDeck, int version = 0, RemotePlayer sender = null)
        {
            if (BattleSystem.instance == null || newDeck == null)
            {
                return;
            }
            if (version > 0)
            {
                if (!IsAuthoritativeDeckStateSender(sender))
                {
                    Debug.LogWarning("[DeckSync] Ignored non-host DeckState. version=" + version);
                    return;
                }
                int currentVersion = usedDeck ? lastAppliedUsedDeckVersion : lastAppliedDeckVersion;
                if (version <= currentVersion)
                {
                    Debug.Log("[DeckSync] Ignored stale DeckState. incoming=" + version + ", current=" + currentVersion + ", usedDeck=" + usedDeck);
                    return;
                }
                if (usedDeck)
                {
                    lastAppliedUsedDeckVersion = version;
                }
                else
                {
                    lastAppliedDeckVersion = version;
                }
                deckStateVersion = Math.Max(deckStateVersion, version);
            }
            deckSyncing = true;
            List<Skill> targetDeck = usedDeck ? BattleSystem.instance.AllyTeam.Skills_UsedDeck : BattleSystem.instance.AllyTeam.Skills_Deck;
            targetDeck.Clear();
            targetDeck.AddRange(newDeck);
            UpdateDeckHashes();
            deckSyncing = false;
        }

        public void RequestDraw(int count)
        {
            if (count <= 0 || !MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                return;
            }

            MessageDispatcher.Send(new RequestDrawMessage { Count = count });
        }

        internal static Skill FindTargetMarkCard()
        {
            var team = BattleSystem.instance.AllyTeam;
            return team.Skills_UsedDeck.Concat(team.Skills_Deck)
                .FirstOrDefault(s => GetSkillKey(s) == GDEItemKeys.Skill_S_SilverStein_13);
        }

        internal TargetMarkDraw TakeTargetMarkCard(ulong recipient, int ticket)
        {
            var card = FindTargetMarkCard();
            if (card == null) return null;
            var dto = SkillSerializer.SkillToDTO(card);
            if (dto == null) return null;
            var team = BattleSystem.instance.AllyTeam;
            bool used = team.Skills_UsedDeck.Contains(card);
            var pile = used ? team.Skills_UsedDeck : team.Skills_Deck;
            pile.Remove(card);
            if (used) lastUsedHash = SkillListHash(pile);
            else lastDeckHash = SkillListHash(pile);
            deckStateVersion++;
            PublishPile(used, pile);
            return new TargetMarkDraw { Recipient = recipient, Ticket = ticket, Card = dto,
                FromDiscard = used, PileVersion = deckStateVersion };
        }

        internal void ReceiveTargetMarkCard(TargetMarkDraw draw, bool mine)
        {
            var team = BattleSystem.instance.AllyTeam;
            var card = mine ? SkillSerializer.CreateSkillFromDTO(draw.Card) : null;
            // The pile snapshot can arrive before or after this ordered reward.
            // Only remove the reserved card locally if the snapshot hasn't done it.
            if (draw.PileVersion > (draw.FromDiscard ? lastAppliedUsedDeckVersion : lastAppliedDeckVersion))
            {
                var pile = draw.FromDiscard ? team.Skills_UsedDeck : team.Skills_Deck;
                RemoveSkillFromList(pile, draw.Card);
                if (draw.FromDiscard) lastUsedHash = SkillListHash(pile);
                else lastDeckHash = SkillListHash(pile);
            }
            if (card != null) BattleSystem.instance.StartCoroutine(AddDrawnSkills(new List<Skill> { card }));
        }

        public void ReceiveDrawRequest(RemotePlayer player, int count)
        {
            if (!MultiplayerDeck_Plugin.IsLobbyOwner || player == null || count <= 0 || BattleSystem.instance == null)
            {
                return;
            }

            BattleSystem.instance.StartCoroutine(AllocateRemoteDraw(player, count));
        }

        private IEnumerator AllocateRemoteDraw(RemotePlayer player, int count)
        {
            List<SkillNetworkDTO> cards = new List<SkillNetworkDTO>();
            BattleTeam team = BattleSystem.instance.AllyTeam;

            for (int i = 0; i < count; i++)
            {
                yield return BattleSystem.instance.StartCoroutine(team.DrawCheck());
                if (team.Skills_Deck.Count == 0)
                {
                    break;
                }

                Skill skill = team.Skills_Deck[0];
                SkillNetworkDTO dto = SkillSerializer.SkillToDTO(skill);
                if (dto != null)
                {
                    cards.Add(dto);
                }
                team.Skills_Deck.RemoveAt(0);
            }

            if (cards.Count == 0)
            {
                yield break;
            }

            deckStateVersion++;
            lastDeckHash = SkillListHash(team.Skills_Deck);
            lastUsedHash = SkillListHash(team.Skills_UsedDeck);
            MessageDispatcher.Send(new DrawResultMessage { TargetPlayerId = player.steamUser.m_SteamID, Version = deckStateVersion, Cards = cards });
            PublishPile(false, team.Skills_Deck);
            PublishPile(true, team.Skills_UsedDeck);
        }

        public void ApplyDrawResult(ulong targetPlayerId, int version, List<SkillNetworkDTO> cards)
        {
            if (BattleSystem.instance == null || cards == null || cards.Count == 0)
            {
                return;
            }
            if (version > 0 && appliedDrawResultVersions.Contains(version))
            {
                Debug.Log("[DeckSync] Ignored duplicated DrawResult. version=" + version);
                return;
            }
            if (version > 0)
            {
                appliedDrawResultVersions.Add(version);
            }
            deckStateVersion = Math.Max(deckStateVersion, version);

            bool targetIsCurrentUser = TogetherManager.currentUser != null &&
                TogetherManager.currentUser.steamUser.m_SteamID == targetPlayerId;

            List<Skill> drawnSkills = new List<Skill>();
            foreach (SkillNetworkDTO dto in cards)
            {
                Skill skill = SkillSerializer.CreateSkillFromDTO(dto);
                deckSyncing = true;
                RemoveSkillFromDecks(dto);
                if (targetIsCurrentUser && skill != null)
                {
                    drawnSkills.Add(skill);
                }
            }

            if (targetIsCurrentUser)
            {
                BattleSystem.instance.StartCoroutine(AddDrawnSkills(drawnSkills));
            }
            else
            {
                UpdateDeckHashes();
                deckSyncing = false;
            }
        }

        private IEnumerator AddDrawnSkills(List<Skill> skills)
        {
            drawResultApplying = true;
            foreach (Skill skill in skills)
            {
                if (skill != null)
                {
                    yield return BattleSystem.instance.StartCoroutine(BattleSystem.instance.AllyTeam._Add(skill, NotDraw: false));
                    BattleSystem.instance.AllyTeam.DeckDrawAni();
                }
            }
            UpdateDeckHashes();
            deckSyncing = false;
            drawResultApplying = false;
        }

        public void ReceiveDeckMutationReport(RemotePlayer player, bool usedDeck, List<Skill> newDeck, int baseVersion)
        {
            if (!MultiplayerDeck_Plugin.IsLobbyOwner || player == null || BattleSystem.instance == null || newDeck == null)
            {
                return;
            }

            List<Skill> targetDeck = usedDeck ? BattleSystem.instance.AllyTeam.Skills_UsedDeck : BattleSystem.instance.AllyTeam.Skills_Deck;
            SendDeckStateWhenChanged();
            if (baseVersion != (usedDeck ? lastAppliedUsedDeckVersion : lastAppliedDeckVersion))
            {
                deckStateVersion++;
                PublishPile(usedDeck, targetDeck);
                return;
            }
            targetDeck.Clear();
            targetDeck.AddRange(newDeck);

            deckStateVersion++;
            UpdateDeckHashes();
            PublishPile(usedDeck, targetDeck);
            //Debug.Log("[DeckSync] Accepted DeckMutationReport. player=" + player.userName + ", usedDeck=" + usedDeck + ", count=" + newDeck.Count + ", version=" + deckStateVersion);
        }

        private void PublishPile(bool usedDeck, List<Skill> cards)
        {
            if (usedDeck) lastAppliedUsedDeckVersion = deckStateVersion;
            else lastAppliedDeckVersion = deckStateVersion;
            MessageDispatcher.Send(new DeckStateMessage { UsedDeck = usedDeck, Skills = cards, Version = deckStateVersion });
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

        private void SendDeckStateWhenChanged()
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer)
            {
                return;
            }
            if (!MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                return;
            }
            if (!battleStartDeckManager.deckReceived)
            {
                return;
            }

            BattleTeam team = BattleSystem.instance.AllyTeam;
            int deckHash = SkillListHash(team.Skills_Deck);
            int usedHash = SkillListHash(team.Skills_UsedDeck);
            bool deckChange = (deckHash != lastDeckHash);
            bool usedChange = (usedHash != lastUsedHash);

            lastDeckHash = deckHash;
            lastUsedHash = usedHash;
            if (deckSyncing)
            {
                deckSyncing = false;
                return;
            }
            if (deckChange)
            {
                deckStateVersion++;
                PublishPile(false, team.Skills_Deck);
            }
            if (usedChange)
            {
                deckStateVersion++;
                PublishPile(true, team.Skills_UsedDeck);
            }
            
        }

        private void SendDeckMutationReportWhenChanged()
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer || MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                return;
            }
            if (!battleStartDeckManager.deckReceived || deckSyncing || drawResultApplying)
            {
                if (deckSyncing && !drawResultApplying)
                {
                    deckSyncing = false;
                }
                return;
            }

            BattleTeam team = BattleSystem.instance.AllyTeam;
            int deckHash = SkillListHash(team.Skills_Deck);
            int usedHash = SkillListHash(team.Skills_UsedDeck);
            bool deckChange = deckHash != lastDeckHash;
            bool usedChange = usedHash != lastUsedHash;

            lastDeckHash = deckHash;
            lastUsedHash = usedHash;

            if (deckChange)
            {
                MessageDispatcher.Send(new DeckMutationReportMessage { BaseVersion = lastAppliedDeckVersion, UsedDeck = false, Skills = team.Skills_Deck });
            }
            if (usedChange)
            {
                MessageDispatcher.Send(new DeckMutationReportMessage { BaseVersion = lastAppliedUsedDeckVersion, UsedDeck = true, Skills = team.Skills_UsedDeck });
            }
        }

        private static int SkillListHash(List<Skill> skills)
        {
            unchecked
            {
                int hash = 17;
                foreach (Skill skill in skills)
                {
                    hash = hash * 31 + GetSkillKey(skill).GetHashCode();
                    hash = hash * 31 + (skill.CharinfoSkilldata?.Seed ?? 0);
                }
                return hash;
            }
        }        

        private void UpdateDeckHashes()
        {
            if (BattleSystem.instance == null || BattleSystem.instance.AllyTeam == null)
            {
                return;
            }

            lastDeckHash = SkillListHash(BattleSystem.instance.AllyTeam.Skills_Deck);
            lastUsedHash = SkillListHash(BattleSystem.instance.AllyTeam.Skills_UsedDeck);
        }

        public static string GetSkillKey(Skill skill)
        {
            if (skill == null || skill.MySkill == null)
            {
                return string.Empty;
            }

            return string.IsNullOrEmpty(skill.MySkill.KeyID) ? skill.MySkill.Key : skill.MySkill.KeyID;
        }

        private static bool IsAuthoritativeDeckStateSender(RemotePlayer sender)
        {
            if (TogetherManager.ActiveLobby == null)
            {
                return false;
            }
            if (sender == null)
            {
                return MultiplayerDeck_Plugin.IsLobbyOwner;
            }
            return TogetherManager.ActiveLobby.ownerID.m_SteamID == sender.steamUser.m_SteamID;
        }

        private static void RemoveSkillFromDecks(SkillNetworkDTO dto)
        {
            if (dto == null || BattleSystem.instance == null)
            {
                return;
            }

            RemoveSkillFromList(BattleSystem.instance.AllyTeam.Skills_Deck, dto);
            RemoveSkillFromList(BattleSystem.instance.AllyTeam.Skills_UsedDeck, dto);
        }

        private static bool RemoveSkillFromList(List<Skill> skills, SkillNetworkDTO dto)
        {
            if (skills == null)
            {
                return false;
            }

            int index = skills.FindIndex(skill =>
                skill != null &&
                skill.CharinfoSkilldata != null &&
                dto.Seed != 0 &&
                skill.CharinfoSkilldata.Seed == dto.Seed);

            if (index < 0)
            {
                index = skills.FindIndex(skill =>
                    GetSkillKey(skill) == dto.SkillKey &&
                    (skill.Master?.Info?.KeyData ?? "") == (dto.MasterKey ?? ""));
            }

            if (index < 0)
            {
                return false;
            }

            skills.RemoveAt(index);
            return true;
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
