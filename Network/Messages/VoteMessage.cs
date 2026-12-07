using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    internal sealed class VoteReminder : NetworkMessage
    {
        internal VoteManager.VoteTheme Theme;
        internal ulong Recipient;
        private byte note;
        internal static void Send(VoteManager.VoteTheme theme)
        {
            var manager = VoteManager.Instance;
            var session = manager.GetVote(theme);
            if (session == null || VoteManager.TravelPaused(theme) || !manager.HasLocalPlayerVotedYes(theme)) return;
            float now = UnityEngine.Time.unscaledTime;
            session.SentReminderNote = now - session.LastReminderSent <= 2f
                ? (byte)System.Math.Min(session.SentReminderNote + 1, VoteChime.HighestNote) : (byte)0;
            session.LastReminderSent = now;
            VoteChime.Play(session.SentReminderNote);
            foreach (var player in TogetherManager.players)
            {
                if (VoteManager.Instance.HasPlayerVotedYes(player, theme)) continue;
                ulong id = player.steamUser.m_SteamID;
                MessageDispatcher.SendTo(new VoteReminder { Theme = theme, Recipient = id, note = session.SentReminderNote }, id);
            }
        }
        public override void Serialize(BinaryWriter writer) { writer.Write((int)Theme); writer.Write(Recipient); writer.Write(note); }
        public override void Deserialize(BinaryReader reader)
        {
            Theme = (VoteManager.VoteTheme)reader.ReadInt32();
            Recipient = reader.ReadUInt64();
            note = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadByte() : (byte)0;
        }
        public override void Handle(RemotePlayer sender)
        {
            if (TogetherManager.currentUser?.steamUser.m_SteamID != Recipient || sender == null) return;
            var manager = VoteManager.Instance;
            var session = manager.GetVote(Theme);
            if (session != null && !VoteManager.TravelPaused(Theme) && manager.HasPlayerVotedYes(sender, Theme) && !manager.HasLocalPlayerVotedYes(Theme))
            {
                session.ReminderFrom = sender.userName;
                session.ReminderUntil = UnityEngine.Time.unscaledTime + 4f;
                VoteChime.Play(note);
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
