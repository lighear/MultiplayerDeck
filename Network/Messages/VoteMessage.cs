using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    internal sealed class VoteReminder : NetworkMessage
    {
        internal VoteManager.VoteTheme Theme;
        internal ulong Recipient;
        public override void Serialize(BinaryWriter writer) { writer.Write((int)Theme); writer.Write(Recipient); }
        public override void Deserialize(BinaryReader reader) { Theme = (VoteManager.VoteTheme)reader.ReadInt32(); Recipient = reader.ReadUInt64(); }
        public override void Handle(RemotePlayer sender)
        {
            if (TogetherManager.currentUser?.steamUser.m_SteamID != Recipient || sender == null) return;
            var manager = VoteManager.Instance;
            var session = manager.GetVote(Theme);
            if (session != null && manager.HasPlayerVotedYes(sender, Theme) && !manager.HasLocalPlayerVotedYes(Theme))
            {
                session.ReminderFrom = sender.userName;
                session.ReminderUntil = UnityEngine.Time.unscaledTime + 4f;
            }
        }
    }

    /// <summary>投票消息。</summary>
    public class VoteMessage : NetworkMessage
    {
        public VoteManager.VoteTheme Theme;
        public ulong PlayerId;
        public bool Cancel;

        public override void Serialize(BinaryWriter bw)
        {
            bw.Write((int)Theme);
            bw.Write(PlayerId);
            bw.Write(Cancel);
        }

        public override void Deserialize(BinaryReader br)
        {
            Theme = (VoteManager.VoteTheme)br.ReadInt32();
            PlayerId = br.ReadUInt64();
            Cancel = br.ReadBoolean();
        }

        public override void Handle(RemotePlayer sender)
        {
            VoteManager.Instance.VoteFromNetwork(Theme, PlayerId, Cancel);
        }
    }
}
