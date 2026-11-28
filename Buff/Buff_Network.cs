using System;
using System.Collections.Generic;
using ChronoArkMod;
using GameDataEditor;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    public abstract class Buff_Network : Buff
    {
        protected void SendBuffEffect(params int[] numbers) => SendBuffEffect(null, numbers);

        protected void SendBuffEffect(IEnumerable<BattleChar> targets, params int[] numbers)
        {
            var opening = BattleSyncManager.Instance.battleStartDeckManager;
            if (!opening.Active || !opening.deckReceived || BuffData == null) return;
            MessageDispatcher.Send(new NetworkBuffEffectMessage(opening.BattleId, BuffData.Key, targets, numbers));
        }

        // 接收器不挂在角色身上。队伍和映射后的目标直接由参数提供。
        protected abstract void RemoteBuffEffect(BattleTeam team, IReadOnlyList<BattleChar> targets, IReadOnlyList<int> numbers);

        internal static void Receive(string key, BattleTeam team, List<BattleChar> targets, int[] numbers)
        {
            if (!GDEDataManager.Get(key, out _)) return;
            var data = new GDEBuffData(key);
            if (string.IsNullOrEmpty(data.ClassName)) return;
            var type = ModManager.GetType(data.ClassName);
            if (type == null || type.IsAbstract || !typeof(Buff_Network).IsAssignableFrom(type)) return;
            var receiver = (Buff_Network)Activator.CreateInstance(type);
            receiver.BuffData = data;
            receiver.RemoteBuffEffect(team, targets, numbers);
        }
    }
}
