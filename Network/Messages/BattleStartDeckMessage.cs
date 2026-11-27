using System.Collections.Generic;
using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    public enum OpeningDeckPhase : byte { Contribution, Prepare, Prepared, Release }

    public class BattleStartDeckMessage : NetworkMessage
    {
        public string Battle, Client;
        public OpeningDeckPhase Phase;
        public BloodMistMessage Mist;
        public List<SkillNetworkDTO> DeckDto;

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Battle);
            writer.Write(Client);
            writer.Write((byte)Phase);
            if (Phase == OpeningDeckPhase.Prepare) Mist.Serialize(writer);
            if (Phase == OpeningDeckPhase.Prepare || Phase == OpeningDeckPhase.Contribution)
                SkillSerializer.SkillDTOListSerialize(writer, DeckDto);
        }

        public override void Deserialize(BinaryReader reader)
        {
            Battle = reader.ReadString();
            Client = reader.ReadString();
            Phase = (OpeningDeckPhase)reader.ReadByte();
            if (Phase == OpeningDeckPhase.Prepare) { Mist = new BloodMistMessage(); Mist.Deserialize(reader); }
            if (Phase == OpeningDeckPhase.Prepare || Phase == OpeningDeckPhase.Contribution)
                DeckDto = SkillSerializer.SkillDTOListDeserialize(reader);
        }

        public override void Handle(RemotePlayer sender) => BattleSyncManager.Instance.battleStartDeckManager.Receive(sender, this);
    }
}
