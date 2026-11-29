using System;
using System.Collections.Generic;
using System.IO;

namespace MultiplayerDeck.Network.Messages
{
    internal sealed class DepartureIntent : NetworkMessage
    {
        internal string Round;
        internal long Revision;
        internal MemberProgress Progress;
        public override void Serialize(BinaryWriter w) { w.Write(Round); w.Write(Revision); w.Write((byte)Progress); }
        public override void Deserialize(BinaryReader r)
        {
            Round = r.ReadString();
            Revision = r.ReadInt64();
            Progress = (MemberProgress)r.ReadByte();
            if (Progress > MemberProgress.ResumeReady) throw new InvalidDataException();
        }
        public override void Handle(RemotePlayer sender) => RoomDeparture.Receive(sender, this);
    }

    internal sealed class DepartureSnapshot : NetworkMessage
    {
        internal string Round;
        internal DeparturePhase Phase;
        internal Dictionary<ulong, MemberProgress> Members;
        public override void Serialize(BinaryWriter w)
        {
            w.Write(Round);
            w.Write((byte)Phase);
            w.Write(Members.Count);
            foreach (var member in Members) { w.Write(member.Key); w.Write((byte)member.Value); }
        }
        public override void Deserialize(BinaryReader r)
        {
            Round = r.ReadString();
            Phase = (DeparturePhase)r.ReadByte();
            int count = r.ReadInt32();
            if (!Guid.TryParseExact(Round, "N", out _) || Phase > DeparturePhase.Resuming ||
                count < 0 || count > 250) throw new InvalidDataException();
            Members = new Dictionary<ulong, MemberProgress>();
            for (int i = 0; i < count; i++)
            {
                ulong id = r.ReadUInt64();
                var progress = (MemberProgress)r.ReadByte();
                if (progress > MemberProgress.ResumeReady) throw new InvalidDataException();
                Members.Add(id, progress);
            }
        }
        public override void Handle(RemotePlayer sender) => RoomDeparture.Receive(sender, this);
    }
}
