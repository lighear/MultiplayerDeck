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
    public class BattleStartDeckManager
    {
        private List<SkillNetworkDTO> combinedDeck = new List<SkillNetworkDTO>();
        private HashSet<ulong> deckContributions = new HashSet<ulong>();
        private bool deckSent;
        public bool deckReceived;
        public bool localDeck;

        public void Initialize()
        {
            combinedDeck.Clear();
            deckContributions.Clear();
            deckSent = false;
            deckReceived = false;
            localDeck = false;
        }

        public void SendRequestForBattleStartDeck()
        {
            if (TogetherManager.ActiveLobby == null || !MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                return;
            }

            if (BattleSystem.instance == null || BattleSystem.instance.AllyTeam == null)
            {
                Debug.LogWarning("[DeckSync] Cannot request deck before BattleSystem is ready.");
                return;
            }

            combinedDeck.AddRange(BattleSystem.instance.AllyTeam.Skills_Deck
                .Select(s => SkillSerializer.SkillToDTO(s))
                .Where(dto => dto != null));

            Debug.Log("[DeckSync] Host deck DTO count: " + combinedDeck.Count);

            if (TogetherManager.players.Count <= 1)
            {
                deckReceived = true;
                return;
            }

            BattleSystem.instance.StartCoroutine(SendRequest());
            IEnumerator SendRequest()
            {
                while (deckContributions.Count < TogetherManager.players.Count - 1)
                {
                    Debug.Log("[DeckSync] Host sending request for battle start deck");

                    MessageDispatcher.Send(new RequestForBattleStartDeckMessage());
                    yield return new WaitForSecondsRealtime(1f);
                }
            }
        }

        public void SendPersonalDeck()
        {
            if (BattleSystem.instance == null || deckSent)
            {
                return;
            }

            int deckCount = BattleSystem.instance.AllyTeam?.Skills_Deck?.Count ?? 0;
            Debug.Log("[DeckSync] Client received request. Send personal deck count: " + deckCount);

            MessageDispatcher.Send(new BattleStartDeckMessage { IsDto = false, Deck = BattleSystem.instance.AllyTeam.Skills_Deck });

            deckSent = true;
        }

        public void ReceiveDeckContribution(RemotePlayer player, List<SkillNetworkDTO> deck)
        {
            if (player == null)
            {
                return;
            }
            ulong playerID = player.steamUser.m_SteamID;
            if (!deckContributions.Contains(playerID))
            {
                if (deck != null)
                {
                    combinedDeck.AddRange(deck.Where(dto => dto != null));
                }
                deckContributions.Add(playerID);

                Debug.Log("[DeckSync] Host received deck contribution. Player ID: " + playerID + ", dto count: " + (deck == null ? -1 : deck.Count));
            }

            if (deckContributions.Count == TogetherManager.players.Count - 1)
            {
                combinedDeck = BattleTeam.Shuffle<SkillNetworkDTO>(combinedDeck);

                List<Skill> newDeck = combinedDeck
                    .Select(s => SkillSerializer.CreateSkillFromDTO(s))
                    .Where(s => s != null).ToList();

                Debug.Log("[DeckSync] Host rebuilt combined deck count: " + newDeck.Count);
                if (combinedDeck.Count > 0 && newDeck.Count == 0)
                {
                    Debug.LogError("[DeckSync] Host rebuilt combined deck as 0. Keeping local deck to avoid clearing it.");
                }
                else
                {
                    BattleSyncManager.Instance.ApplyDeckState(false, newDeck);
                }
                deckReceived = true;

                SendCombinedDeck();
            }
        }

        public void SendCombinedDeck()
        {
            if (BattleSystem.instance == null)
            {
                return;
            }

            Debug.Log("[DeckSync] Host sending combined DTO count: " + combinedDeck.Count);
            MessageDispatcher.Send(new BattleStartDeckMessage { IsDto = true, DeckDto = combinedDeck });
        }

        public void ReceiveCombinedDeck(RemotePlayer player, List<Skill> deck)
        {
            Debug.Log("[DeckSync] Client ReceiveCombinedDeck deck count: " + (deck == null ? -1 : deck.Count));

            if (TogetherManager.ActiveLobby == null || MultiplayerDeck_Plugin.IsLobbyOwner)
            {
                return;
            }

            if (deck == null || deck.Count == 0)
            {
                Debug.LogError("[DeckSync] Client received empty combined deck. Keeping local deck and releasing battle start wait.");
                deckReceived = true;
                return;
            }

            BattleSyncManager.Instance.ApplyDeckState(false, deck);
            deckReceived = true;
        }
    }
}
