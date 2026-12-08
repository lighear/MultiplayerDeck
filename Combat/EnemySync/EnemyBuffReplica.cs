using GameDataEditor;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    internal sealed class EnemyBuffReplica
    {
        internal const string DummyEnemySource = "DummyCharEnemy";
        internal readonly Dictionary<BattleChar, SharedSoulStigma> SoulMarks = new Dictionary<BattleChar, SharedSoulStigma>();
        private readonly Dictionary<Buff,float> defense = new Dictionary<Buff,float>();
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<StackBuff, EnemyChange> layers =
            new System.Runtime.CompilerServices.ConditionalWeakTable<StackBuff, EnemyChange>();
        private readonly Dictionary<Buff, ulong> constrictOwners = new Dictionary<Buff, ulong>();
        internal bool GrantsIndependentConstrict(Buff buff)
        {
            var layer = buff.StackInfo.FirstOrDefault(s => s.RemainTime == 0) ?? buff.StackInfo.FirstOrDefault();
            if (layer != null && layers.TryGetValue(layer, out var change))
                return change.AppliedBy == TogetherManager.currentUser.steamUser.m_SteamID;
            return !constrictOwners.TryGetValue(buff, out var owner) || owner == TogetherManager.currentUser.steamUser.m_SteamID;
        }

        private readonly HashSet<string> unconfirmed = new HashSet<string>();
        private readonly HashSet<string> displaced = new HashSet<string>();
        private readonly Dictionary<BattleChar, StackBuff> sacrifice = new Dictionary<BattleChar, StackBuff>();
        private readonly Dictionary<(BattleChar,string), HashSet<string>> knownLayers = new Dictionary<(BattleChar,string), HashSet<string>>();

        private void TrackLayer(Buff buff, StackBuff layer, EnemyChange change)
        {
            layers.Add(layer, change);
            if (buff is B_Queen_1_T) constrictOwners[buff] = change.AppliedBy;
            if (buff is B_ShadowPriest_7_T stigma)
                SoulMarks[buff.BChar] = new SharedSoulStigma(stigma, layer.UseState, change);
            if (buff is B_ShadowPriest_4_T)
            {
                sacrifice[buff.BChar] = layer;
                change.RemainingHits = 2;
            }
            var key = (buff.BChar, change.Key);
            if (!knownLayers.TryGetValue(key, out var ids)) knownLayers[key] = ids = new HashSet<string>();
            ids.Add(change.Layer);
        }

        internal string[] DispelledLayers(Buff buff) =>
            knownLayers.TryGetValue((buff.BChar, buff.BuffData.Key), out var ids) ? ids.ToArray() : Array.Empty<string>();

        internal static bool Supports(string key) => VanillaEnemyBuffs.Effects.Contains(key);

        internal string[] LayerIds(IEnumerable<StackBuff> selected) =>
            selected.Select(s => layers.TryGetValue(s, out var change) ? change.Layer : null)
                .Where(id => id != null).ToArray();

        internal bool TrackLocal(Buff buff, EnemyChange change)
        {
            var layer = buff.StackInfo.Last();
            if (layers.TryGetValue(layer, out _)) return false;
            change.Layer = Guid.NewGuid().ToString("N");
            TrackLayer(buff, layer, change);
            if (!MultiplayerDeck_Plugin.IsLobbyOwner) unconfirmed.Add(change.Layer);
            return true;
        }

        internal EnemyChange RemoteLayer(StackBuff layer) =>
            layers.TryGetValue(layer, out var data) && data.Remote ? data : null;

        internal ulong LastApplier(Buff buff) => buff.StackNum > 0 &&
            layers.TryGetValue(buff.StackInfo.Last(), out var change) ? change.AppliedBy : 0;

        internal EnemyChange Layer(StackBuff layer) => layers.TryGetValue(layer, out var data) ? data : null;
        internal StackBuff Sacrifice(BattleChar target) => sacrifice.TryGetValue(target, out var layer) ? layer : null;

        internal void ForgetSacrifice(BattleChar target, string[] removed)
        {
            if (sacrifice.TryGetValue(target, out var layer) && removed.Contains(Layer(layer).Layer)) sacrifice.Remove(target);
        }

        internal void RefreshStat(Buff buff)
        {
            if (defense.TryGetValue(buff, out float value)) buff.PlusStat.def = value;
        }
        internal void UseLocalStat(Buff buff) => defense.Remove(buff);

        private static BattleChar Source(string key)
        {
            var team = BattleSystem.instance.AllyTeam;
            return team.Chars.FirstOrDefault(c => c != null && c.Info.KeyData == key) ??
                team.AliveChars.FirstOrDefault() ?? team.LucyAlly;
        }

        private static Buff Attach(BattleChar target, string key, BattleChar source, int remaining)
        {
            // The caster already rolled resistance. Construct the accepted effect without
            // replaying the original BuffAdd roll, relic callbacks or the Resist reward.
            var buff = Buff.DataToBuff(new GDEBuffData(key), target, source, remaining, false, 0);
            target.BuffAddDelay(buff, true);
            return buff;
        }

        internal void ConfirmLocal(BattleChar target, EnemyChange change, EnemyRoster roster)
        {
            if (change.Kind != EnemyChangeKind.Apply || !unconfirmed.Remove(change.Layer)) return;
            // Local input is immediate. Order simultaneous applications at the cap in the
            // same order the host accepted them, without refreshing a locally expired layer.
            if (displaced.Remove(change.Layer)) { ApplyCommand(target, change, roster); return; }
            var buff = target.BuffReturn(change.Key, false);
            var layer = buff?.StackInfo.FirstOrDefault(s => layers.TryGetValue(s, out var added) && added.Layer == change.Layer);
            if (layer == null || layer == buff.StackInfo.Last()) return;
            buff.StackInfo.Remove(layer);
            buff.StackInfo.Add(layer);
            buff.BuffStatUpdate();
        }

        internal Buff ApplyCommand(BattleChar target, EnemyChange change, EnemyRoster roster)
        {
            if (!Supports(change.Key)) return null;
            if (change.Removed != null) ForgetSoulMark(target, change.Removed);
            if (change.Key == GDEItemKeys.Buff_B_ShadowPriest_4_T && change.Removed != null)
                ForgetSacrifice(target, change.Removed);
            var buff = target.BuffReturn(change.Key, false);
            if (change.Kind == EnemyChangeKind.Apply)
            {
                BattleChar source;
                if (change.SourceEnemy == null) source = Source(change.Source);
                else if (change.SourceEnemy == DummyEnemySource) source = BattleSystem.instance.DummyCharEnemy;
                else if (!roster.Actors.TryGetValue(change.SourceEnemy, out source)) source = target;
                if (ReferenceEquals(source, null) || (change.SourceEnemy != DummyEnemySource && source == null)) return null;
                if (buff == null) buff = Attach(target, change.Key, source, change.Amount);
                else
                {
                    if (buff.StackNum >= Math.Max(1, buff.BuffData.MaxStack))
                    {
                        int index = buff.StackInfo.FindIndex(s => s.RemainTime < change.Amount);
                        index = Math.Max(0, index);
                        if (layers.TryGetValue(buff.StackInfo[index], out var old) && unconfirmed.Contains(old.Layer))
                            displaced.Add(old.Layer);
                        buff.StackInfo.RemoveAt(index);
                    }
                    buff.StackInfo.Add(new StackBuff { UseState = source, RemainTime = change.Amount });
                    buff.FirstTurn = false;
                    buff.EffectOut = false;
                    buff.Init();
                }
                var layer = buff.StackInfo[buff.StackNum - 1];
                layer.RemainTime = change.Amount;
                change.Remote = true;
                TrackLayer(buff, layer, change);
                buff.BuffStat();
                if (change.Key == GDEItemKeys.Buff_B_Queen_1_T || change.Key == GDEItemKeys.Buff_B_Hein_T_2)
                {
                    defense[buff] = change.Defense;
                    buff.PlusStat.def = change.Defense;
                }
                if (change.Key == "B_Queen_6_T") buff.Init();
                target.Info.GetStatUpdate();
                return buff;
            }
            else if (buff != null && change.Removed != null)
            {
                var removed = new HashSet<string>(change.Removed);
                int count = buff.StackInfo.RemoveAll(layer => layers.TryGetValue(layer, out var added) && removed.Contains(added.Layer));
                if (count == 0) return null;
                if (buff.StackNum == 0)
                {
                    // The network removal already consumed the layers. Play the native exit effect once.
                    if (buff.BE != null) BattleSystem.DelayInput(BattleSystem.instance.BuffDeleteDelay(buff, false));
                    buff.SetDestroyBuffTrue(false);
                }
                else buff.BuffStatUpdate();
                target.Info.GetStatUpdate();
            }
            return null;
        }

        internal void ForgetSoulMark(BattleChar target, string[] removed)
        {
            if (SoulMarks.TryGetValue(target, out var mark) && removed.Contains(mark.Layer.Layer))
                SoulMarks.Remove(target);
        }
    }
}
