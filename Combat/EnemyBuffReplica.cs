using GameDataEditor;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    internal sealed class EnemyBuffReplica
    {
        private readonly Dictionary<Buff,float> defense = new Dictionary<Buff,float>();
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<StackBuff, EnemyChange> layers =
            new System.Runtime.CompilerServices.ConditionalWeakTable<StackBuff, EnemyChange>();
        private readonly HashSet<string> unconfirmed = new HashSet<string>();
        private readonly HashSet<string> displaced = new HashSet<string>();
        private readonly Dictionary<(BattleChar,string), HashSet<string>> knownLayers = new Dictionary<(BattleChar,string), HashSet<string>>();

        private void TrackLayer(Buff buff, StackBuff layer, EnemyChange change)
        {
            layers.Add(layer, change);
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

        internal bool TryTick(Buff buff, out int amount)
        {
            amount = 0;
            if (!buff.StackInfo.Any(s => layers.TryGetValue(s, out var c) && c.Remote)) return false;
            var effect = buff.BuffData.Tick;
            if (effect == null) return false;
            foreach (var layer in buff.StackInfo)
            {
                layers.TryGetValue(layer, out var remote);
                if (remote != null && !remote.Remote) remote = null;
                float attack = remote?.Attack ?? layer.UseState.GetStat.atk;
                float healing = remote?.Healing ?? layer.UseState.GetStat.reg;
                amount += BattleChar.CalculationResult(attack, effect.DMG_Per, effect.DMG_Base + buff.PlusDamageTick);
                amount -= BattleChar.CalculationResult(healing, effect.HEAL_Per, effect.HEAL_Base + buff.PlusHealTick);
                amount -= (int)Misc.PerToNum(buff.BChar.GetStat.maxhp, effect.HEAL_MaxHpPer);
            }
            return true;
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

        internal void ApplyCommand(BattleChar target, EnemyChange change, EnemyRoster roster)
        {
            if (!Supports(change.Key)) return;
            var buff = target.BuffReturn(change.Key, false);
            if (change.Kind == EnemyChangeKind.Apply)
            {
                BattleChar source;
                if (change.SourceEnemy == null) source = Source(change.Source);
                else if (!roster.Actors.TryGetValue(change.SourceEnemy, out source)) source = target;
                if (source == null) return;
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
            }
            else if (buff != null && change.Removed != null)
            {
                var removed = new HashSet<string>(change.Removed);
                int count = buff.StackInfo.RemoveAll(layer => layers.TryGetValue(layer, out var added) && removed.Contains(added.Layer));
                if (count == 0) return;
                if (buff.StackNum == 0) buff.SetDestroyBuffTrue(false);
                else buff.BuffStatUpdate();
                target.Info.GetStatUpdate();
            }
        }
    }
}
