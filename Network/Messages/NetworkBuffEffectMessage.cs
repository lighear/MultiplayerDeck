using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiplayerDeck.Network.Messages
{
    public sealed class NetworkBuffEffectMessage : NetworkMessage
    {
        private string battleId, buffKey;
        private List<BattleTarget> targets;
        private int[] numbers;

        public NetworkBuffEffectMessage() { }

        internal NetworkBuffEffectMessage(string battleId, string buffKey, IEnumerable<BattleChar> targets, int[] numbers)
        {
            this.battleId = battleId;
            this.buffKey = buffKey;
            this.targets = BattleTarget.Capture(targets);
            this.numbers = numbers ?? Array.Empty<int>();
        }

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(battleId);
            writer.Write(buffKey);
            BattleTarget.Write(writer, targets);
            writer.Write(numbers.Length);
            foreach (int value in numbers) writer.Write(value);
        }

        public override void Deserialize(BinaryReader reader)
        {
            battleId = reader.ReadString();
            buffKey = reader.ReadString();
            targets = BattleTarget.Read(reader);
            int count = reader.ReadInt32();
            if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / sizeof(int))
                throw new InvalidDataException("Invalid buff value count");
            numbers = new int[count];
            for (int i = 0; i < count; i++) numbers[i] = reader.ReadInt32();
        }

        public override void Handle(RemotePlayer sender)
        {
            var opening = BattleSyncManager.Instance.battleStartDeckManager;
            if (!opening.Active || !opening.Prepared || opening.BattleId != battleId) return;
            var battle = BattleSystem.instance;
            var resolved = targets.Select(t => t.Resolve(battle)).Where(t => t != null).ToList();
            if (targets.Count == 0 || resolved.Count > 0)
                Buff_Network.Receive(buffKey, battle.AllyTeam, resolved, numbers);
        }
    }
}
