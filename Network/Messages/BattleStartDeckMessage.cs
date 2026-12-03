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
        internal string PopcornMap;
        internal BarrelRelics Barrels;

        public override void Serialize(BinaryWriter writer)
        {
            writer.Write(Battle);
            writer.Write(Client);
            writer.Write((byte)Phase);
            if (Phase == OpeningDeckPhase.Prepare) Mist.Serialize(writer);
            if (Phase == OpeningDeckPhase.Prepare || Phase == OpeningDeckPhase.Contribution)
            {
                SkillSerializer.SkillDTOListSerialize(writer, DeckDto);
                if (DeckDto != null)
                    foreach (var card in DeckDto) writer.Write(card.InInitialDeck);
                writer.Write(PopcornMap ?? "");
                writer.Write((byte)Barrels);
            }
        }

        public override void Deserialize(BinaryReader reader)
        {
            Battle = reader.ReadString();
            Client = reader.ReadString();
            Phase = (OpeningDeckPhase)reader.ReadByte();
            if (Phase == OpeningDeckPhase.Prepare) { Mist = new BloodMistMessage(); Mist.Deserialize(reader); }
            if (Phase == OpeningDeckPhase.Prepare || Phase == OpeningDeckPhase.Contribution)
            {
                DeckDto = SkillSerializer.SkillDTOListDeserialize(reader);
                long remaining = reader.BaseStream.Length - reader.BaseStream.Position;
                if (remaining != 0 && remaining < DeckDto.Count) throw new InvalidDataException("Invalid opening card origins");
                // Older peers only supplied the opening list. Treat those cards as ordinary deck cards.
                foreach (var card in DeckDto) card.InInitialDeck = remaining == 0 || reader.ReadBoolean();
                if (reader.BaseStream.Position < reader.BaseStream.Length) PopcornMap = reader.ReadString();
                if (reader.BaseStream.Position < reader.BaseStream.Length) Barrels = (BarrelRelics)reader.ReadByte();
            }
        }

        public override void Handle(RemotePlayer sender) => BattleSyncManager.Instance.battleStartDeckManager.Receive(sender, this);
    }
}
