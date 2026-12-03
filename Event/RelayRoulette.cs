using System;
using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using Newtonsoft.Json;
using UnityEngine;
using Keys = GameDataEditor.GDEItemKeys;
using Random = UnityEngine.Random;

namespace MultiplayerDeck
{
    public sealed class RelayRouletteState : EventState
    {
        public int Round;
        public ulong Spinner;
        public bool Spinning, Failed;
        public bool AlternateMotion;
        public string[] Prizes;
        public string Result;
        public bool RewardInStopReceipt;
        public int StopTick = -1;
        public float Elapsed, BrakeAt = -1f;
        public Dictionary<ulong, List<string>> Unclaimed = new Dictionary<ulong, List<string>>();

        // Only elapsed time travels across the network. Each machine has its own Unity clock.
        private float checkpoint = Time.time;
        [JsonIgnore] internal float Playhead => Elapsed + (Time.time - checkpoint);
        internal void MarkTime(float elapsed)
        {
            Elapsed = elapsed;
            checkpoint = Time.time;
        }
    }

    public sealed class RelayRoulette : NetworkEventPanel
    {
        private static readonly int[] Chances = { 100, 80, 65, 50, 35, 20 };
        // 60 is divisible by each pool size (3, 4 or 5), even for a single percentage point.
        internal const int Circle = 100 * 60;
        internal const float IntroDuration = 5f;
        internal const float AllowStop = IntroDuration + 2.5f;
        internal const float CloseDelay = 0.5f;

        protected override int ItemSlots => 0;
        public override bool IsFinished(EventState shared)
        {
            var state = (RelayRouletteState)shared;
            return !state.Spinning && (state.Failed || state.Round >= Chances.Length);
        }
        protected override string Description => Loc.Text("MD_RelayRoulette_Description");
        internal static int Level(int round) => Math.Min(round, Chances.Length);
        internal static int Chance(int round) => Chances[Level(round) - 1];
        internal static string PlayerName(ulong id) =>
            TogetherManager.players.FirstOrDefault(p => p.steamUser.m_SteamID == id)?.userName ?? Loc.Text("MD_RelayRoulette_Teammate");

        public override void EventOpen() => Refresh();
        protected override void Refresh()
        {
            var state = (RelayRouletteState)State;
            bool finished = IsFinished(state);
            int round = state.Spinning || finished ? state.Round : state.Round + 1;
            bool canSpin = !state.Spinning && !finished && (state.Round == 0 || state.Spinner != Self);
            Option(0, state.Spinning ? Loc.Text("MD_RelayRoulette_Spinning") : canSpin ? Loc.Text("MD_RelayRoulette_Spin") : Loc.Text("MD_RelayRoulette_AwaitRelay"), canSpin, !finished);
            if (state.Failed) Explain(Loc.Format("MD_RelayRoulette_Failed", PlayerName(state.Spinner)));
            else if (finished) Explain(Loc.Format("MD_RelayRoulette_Won", PlayerName(state.Spinner)));
            else Explain(Loc.Format("MD_RelayRoulette_Level", Level(round)) + "\n" +
                (state.Spinning ? Loc.Format("MD_RelayRoulette_PlayerSpinning", PlayerName(state.Spinner)) : state.Round == 0 ? Description :
                 Loc.Format("MD_RelayRoulette_Passed", PlayerName(state.Spinner))));
        }

        protected override void Choose(int button) => Submit("spin", slot: ((RelayRouletteState)State).Round);

        private static string[] DrawPrizes(int level)
        {
            // Resolve random entries once on the host, so every preview matches the actual prize.
            // Previewing an equipment prize should not mark it as obtained in the native loot history.
            switch (level)
            {
                case 1:
                    GDEDataManager.GetAllDataKeysBySchema(GDESchemaKeys.Item_Scroll, out var scrolls);
                    return new[] { Keys.Item_Consume_Herb, Keys.Item_Consume_SodaWater,
                        scrolls[Random.Range(0, scrolls.Count)],
                        Keys.Item_Consume_Bread, Keys.Item_Consume_SmallBarrierMachine };
                case 2:
                    return new[] { PlayData.GetEquipRandom(0, true, null), ItemBase.GetPotionRandom().itemkey, Keys.Item_Consume_SkillBookCharacter };
                case 3:
                    return new[] { PlayData.GetEquipRandom(1, true, null), Keys.Item_Consume_SkillBookInfinity, Keys.Item_Consume_SkillBookSuport, Keys.Item_Misc_Item_Key };
                case 4:
                    return new[] { PlayData.GetEquipRandom(2, true, null), Keys.Item_Consume_ArtifactPouch, Keys.Item_Consume_GoldenBread, Keys.Item_Consume_GoldenApple };
                case 5:
                    return new[] { PlayData.GetEquipRandom(3, true, null), Keys.Item_Consume_SkillBookCharacter_Rare, Keys.Item_Consume_Celestial, Keys.Item_Consume_SkillBookLucy };
                default:
                    return new[] { PlayData.GetEquipRandom(4, true, null), Keys.Item_Consume_SkillBookLucy_Rare, Keys.Item_Consume_EquipPouch };
            }
        }

        internal static int PrizeWidth(RelayRouletteState state) => Chance(state.Round) * 60 / state.Prizes.Length;

        internal static int PrizeAt(RelayRouletteState state, int tick)
        {
            int index = tick / PrizeWidth(state);
            return index < state.Prizes.Length ? index : -1;
        }

        internal static int LandingTick(RelayRouletteState state)
        {
            if (state.StopTick >= 0) return state.StopTick;
            // A spin saved by the old fixed-sector wheel already has a decided award.
            int index = Array.IndexOf(state.Prizes, state.Result);
            int width = PrizeWidth(state);
            return index >= 0 ? index * width + width / 2 : (state.Prizes.Length * width + Circle) / 2;
        }

        public override bool Transact(EventState shared, ulong player, EventRequest request, EventReceipt receipt)
        {
            var state = (RelayRouletteState)shared;
            if (request.Action == "claim")
            {
                if (!state.Unclaimed.TryGetValue(player, out var prizes) || prizes.Count == 0) return false;
                receipt.Grant = EventItem.Pack(ItemBase.GetItem(prizes[0]));
                receipt.RewardWindow = true;
                prizes.RemoveAt(0);
                if (prizes.Count == 0) state.Unclaimed.Remove(player);
                return true;
            }
            if (request.Slot != state.Round) return false;
            if (request.Action == "stop" && state.Spinning && state.Spinner == player && state.BrakeAt < 0 &&
                state.Playhead >= AllowStop && int.TryParse(request.Key, out int tick) && tick >= 0 && tick < Circle)
            {
                StopAt(state, tick, state.Playhead);
                if (state.Result != null)
                {
                    receipt.Grant = EventItem.Pack(ItemBase.GetItem(state.Result));
                    receipt.RewardWindow = true;
                    state.RewardInStopReceipt = true;
                }
                return true;
            }
            if (request.Action != "spin" || state.Failed || state.Spinning || state.Round >= Chances.Length ||
                (state.Round > 0 && state.Spinner == player)) return false;
            state.Prizes = DrawPrizes(Level(state.Round + 1));
            state.Round++;
            state.Spinner = player;
            state.AlternateMotion = Random.Range(0, 2) == 1;
            state.Result = null;
            state.RewardInStopReceipt = false;
            state.StopTick = -1;
            state.BrakeAt = -1;
            state.MarkTime(0);
            state.Spinning = true;
            return true;
        }

        private static void StopAt(RelayRouletteState state, int tick, float elapsed)
        {
            state.StopTick = tick;
            int prize = PrizeAt(state, state.StopTick);
            state.Result = prize < 0 ? null : state.Prizes[prize];
            state.BrakeAt = elapsed;
            state.MarkTime(elapsed);
        }

        public override bool Advance(EventState shared)
        {
            var state = (RelayRouletteState)shared;
            if (!state.Spinning) return false;
            float elapsed = state.Playhead;
            bool finished = state.BrakeAt >= 0 && elapsed >= state.BrakeAt + CloseDelay + 2f;
            if (!finished && elapsed - state.Elapsed < 0.5f)
                return false;
            // A connected player can aim indefinitely, just like at the casino.
            if (state.BrakeAt < 0 && elapsed >= AllowStop &&
                !TogetherManager.players.Any(p => p.steamUser.m_SteamID == state.Spinner) &&
                RelayWheelView.TryGetTick(state, out int tick))
                StopAt(state, tick, elapsed);
            else if (finished)
            {
                state.Spinning = false;
                state.Failed = state.Result == null;
                // Disconnected spinners and older mid-spin saves still collect via claim.
                if (!state.Failed && !state.RewardInStopReceipt)
                {
                    if (!state.Unclaimed.TryGetValue(state.Spinner, out var prizes))
                        state.Unclaimed[state.Spinner] = prizes = new List<string>();
                    prizes.Add(state.Result);
                }
            }
            state.MarkTime(elapsed);
            return true;
        }

        public override bool SettleLocal(EventState shared, LocalEventState local)
        {
            var state = (RelayRouletteState)shared;
            if (state.Spinning) RelayWheelView.Show(state);
            if (local.Pending == null && state.Unclaimed.ContainsKey(Self)) Submit("claim");
            return false;
        }
    }
}
