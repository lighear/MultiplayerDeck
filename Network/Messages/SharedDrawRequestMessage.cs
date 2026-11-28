using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    /// <summary>抽牌请求消息。</summary>
    public class SharedDrawRequestMessage : NetworkMessage
    {
        internal string Battle;
        internal int Sequence;
        internal SkillNetworkDTO Selected;

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write(Battle); bw.Write(Sequence);
            if (Selected != null) SkillSerializer.WriteDTO(bw, Selected);
        }

        public override void Deserialize(BinaryReader br)
        {
            Battle = br.ReadString(); Sequence = br.ReadInt32();
            if (br.BaseStream.Position < br.BaseStream.Length) Selected = SkillSerializer.ReadDTO(br);
        }

        public override void Handle(RemotePlayer sender)
        {
            BattleSyncManager.Instance.ReceiveDrawRequest(sender, this);
        }
    }
}
