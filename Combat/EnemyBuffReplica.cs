using GameDataEditor;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiplayerDeck
{
    internal sealed class EnemyBuffReplica
    {
        private readonly Dictionary<Buff,int> ids = new Dictionary<Buff,int>();
        private readonly Dictionary<Buff,float> defense = new Dictionary<Buff,float>();
        private int nextId;
        internal static bool Supports(string key) =>
            key == GDEItemKeys.Buff_B_Queen_1_T || key == GDEItemKeys.Buff_B_Hein_T_2;

        internal int AssignId(Buff buff)
        {
            if (!ids.TryGetValue(buff, out int id)) ids[buff] = id = ++nextId;
            return id;
        }
        internal void Predict(Buff buff, int sequence) { if (sequence > 0) ids[buff] = -sequence; }
        internal int KnownId(Buff buff) => ids.TryGetValue(buff, out int id) ? id : 0;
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

        private static bool Shared(Buff buff) => buff != null && !buff.DestroyBuff &&
            Supports(buff.BuffData.Key) && buff.StackNum > 0 && buff.Usestate_F?.Info.Ally == true;

        internal EnemyState Capture(string id, BattleChar target)
        {
            var state = new EnemyState { Enemy = id, Hp = target == null ? 0 : target.HP };
            if (target == null || target.IsDead) return state;
            foreach (var buff in target.Buffs.Where(Shared))
            {
                AssignId(buff);
                state.Buffs.Add(new EnemyBuffState {
                    Key = buff.BuffData.Key, Instance = ids[buff], Lifetime = buff.LifeTime,
                    Defense = buff.PlusStat.def, Remaining = buff.StackInfo.Select(s => s.RemainTime).ToArray(),
                    Sources = buff.StackInfo.Select(s => s.UseState?.Info.KeyData ?? "").ToArray()
                });
            }
            return state;
        }

        private static Buff Find(BattleChar target, string key) =>
            target.Buffs.FirstOrDefault(b => Shared(b) && b.BuffData.Key == key);

        private static Buff Attach(BattleChar target, string key, BattleChar source, int remaining)
        {
            // The caster already rolled resistance. Construct the accepted effect without
            // replaying the original BuffAdd roll, relic callbacks or the Resist reward.
            var buff = Buff.DataToBuff(new GDEBuffData(key), target, source, remaining, false, 0);
            target.BuffAddDelay(buff, true);
            return buff;
        }

        internal void ApplyCommand(BattleChar target, EnemyChange change)
        {
            if (!Supports(change.Key)) return;
            var buff = Find(target, change.Key);
            if (change.Kind == EnemyChangeKind.Apply)
            {
                var source = Source(change.Source);
                if (source == null) return;
                if (buff == null) buff = Attach(target, change.Key, source, change.Amount);
                else
                {
                    if (buff.StackNum >= Math.Max(1, buff.BuffData.MaxStack))
                    {
                        int index = buff.StackInfo.FindIndex(s => s.RemainTime < change.Amount);
                        buff.StackInfo.RemoveAt(Math.Max(0,index));
                    }
                    buff.StackInfo.Add(new StackBuff { UseState = source, RemainTime = change.Amount });
                }
                defense[buff] = change.Defense;
                buff.PlusStat.def = change.Defense;
                target.Info.GetStatUpdate();
            }
            else if (buff != null && (change.Instance > 0 && KnownId(buff) == change.Instance))
            {
                if (change.Kind == EnemyChangeKind.Remove) buff.SetDestroyBuffTrue(false);
                if (change.Kind == EnemyChangeKind.RemoveStacks)
                {
                    int count = Math.Min(buff.StackNum, Math.Max(0, change.Amount));
                    buff.StackInfo.RemoveRange(0, count);
                    target.Info.GetStatUpdate();
                    if (buff.StackNum == 0) buff.SetDestroyBuffTrue(false);
                }
            }
        }

        internal void Reconcile(BattleChar target, EnemyState state)
        {
            foreach (var existing in target.Buffs.Where(Shared).ToArray())
                if (!state.Buffs.Any(s => s.Key == existing.BuffData.Key))
                    existing.SetDestroyBuffTrue(false);

            foreach (var item in state.Buffs)
            {
                if (!Supports(item.Key) || item.Remaining.Length == 0 || item.Remaining.Length != item.Sources.Length) continue;
                var buff = Find(target, item.Key);
                var source = Source(item.Sources[0]);
                if (source == null) continue;
                if (buff == null) buff = Attach(target, item.Key, source, item.Remaining[0]);
                if (KnownId(buff) == item.Instance && buff.LifeTime == item.Lifetime &&
                    buff.PlusStat.def == item.Defense && buff.StackInfo.Select(s => s.RemainTime).SequenceEqual(item.Remaining) &&
                    buff.StackInfo.Select(s => s.UseState).SequenceEqual(item.Sources.Select(Source))) continue;
                ids[buff] = item.Instance;
                defense[buff] = item.Defense;
                buff.StackInfo.Clear();
                for (int i = 0; i < item.Remaining.Length; i++)
                    buff.StackInfo.Add(new StackBuff { UseState = Source(item.Sources[i]), RemainTime = item.Remaining[i] });
                buff.LifeTime = item.Lifetime;
                buff.PlusStat.def = item.Defense;
                if (buff.Timer != null && item.Lifetime > 0)
                    buff.Timer.fillAmount = 1f - (float)item.Remaining.Max() / item.Lifetime;
                buff.BuffStatUpdate();
                target.Info.GetStatUpdate();
            }
        }
    }
}
