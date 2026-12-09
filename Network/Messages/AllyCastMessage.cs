using System.IO;
using System.Linq;

namespace MultiplayerDeck.Network.Messages
{
    internal enum AllyCastStep : byte { Inspect, Targets, Prepare, Ready, Commit, Cancel, Rejected, Done, Failed, Busy, PopeResolved, InspectItem }

    internal sealed class AllyCastTarget
    {
        internal int Slot, CasterSlot, HP, MaxHP, Recovery;
        internal string Key, Name, Ticket;
    }

    internal sealed class AllyCastMessage : NetworkMessage
    {
        internal string Battle, Selection, Attempt, Ticket, ItemKey;
        internal int ThuribleHeal;
        internal ulong Recipient;
        internal AllyCastStep Step;
        internal SkillNetworkDTO Card;
        internal bool Basic, Free, ExtraAction, PopeControlled;
        internal AllyCastTarget[] Targets;
        internal int Slot, CasterSlot, Cost;

        public override void Serialize(BinaryWriter w)
        {
            w.Write(Battle); w.Write(Selection); w.Write(Recipient); w.Write((byte)Step);
            if (Step == AllyCastStep.InspectItem)
            {
                w.Write(ItemKey); w.Write(ThuribleHeal);
                return;
            }
            if (Step == AllyCastStep.Inspect)
            {
                SkillSerializer.WriteDTO(w, Card); w.Write(Basic); w.Write(Free);
                if (PopeControlled) w.Write(true);
                return;
            }
            if (Step == AllyCastStep.Targets)
            {
                w.Write(Targets.Length);
                foreach (var t in Targets)
                {
                    w.Write(t.Slot); w.Write(t.CasterSlot); w.Write(t.Key); w.Write(t.Name);
                    w.Write(t.HP); w.Write(t.MaxHP); w.Write(t.Recovery); w.Write(t.Ticket);
                }
                return;
            }
            w.Write(Attempt);
            if (Step == AllyCastStep.Prepare) { w.Write(Slot); w.Write(CasterSlot); w.Write(Cost); w.Write(Ticket); }
            if (Step == AllyCastStep.Done) w.Write(ExtraAction);
        }

        public override void Deserialize(BinaryReader r)
        {
            Battle = r.ReadString(); Selection = r.ReadString(); Recipient = r.ReadUInt64(); Step = (AllyCastStep)r.ReadByte();
            if (Step == AllyCastStep.InspectItem)
            {
                ItemKey = r.ReadString(); ThuribleHeal = r.ReadInt32();
                return;
            }
            if (Step == AllyCastStep.Inspect)
            {
                Card = SkillSerializer.ReadDTO(r); Basic = r.ReadBoolean(); Free = r.ReadBoolean();
                PopeControlled = r.BaseStream.Position < r.BaseStream.Length && r.ReadBoolean();
                return;
            }
            if (Step == AllyCastStep.Targets)
            {
                int count = r.ReadInt32();
                if (count < 0 || count > 128) throw new InvalidDataException();
                Targets = new AllyCastTarget[count];
                for (int i = 0; i < count; i++)
                    Targets[i] = new AllyCastTarget { Slot = r.ReadInt32(), CasterSlot = r.ReadInt32(), Key = r.ReadString(),
                        Name = r.ReadString(), HP = r.ReadInt32(), MaxHP = r.ReadInt32(), Recovery = r.ReadInt32(), Ticket = r.ReadString() };
                return;
            }
            Attempt = r.ReadString();
            if (Step == AllyCastStep.Prepare) { Slot = r.ReadInt32(); CasterSlot = r.ReadInt32(); Cost = r.ReadInt32(); Ticket = r.ReadString(); }
            if (Step == AllyCastStep.Done) ExtraAction = r.ReadBoolean();
        }

        internal AllyCastMessage Reply(ulong to, AllyCastStep step) => new AllyCastMessage {
            Battle = Battle, Selection = Selection, Attempt = Attempt, Recipient = to, Step = step
        };

        public override void Handle(RemotePlayer sender)
        {
            if (TogetherManager.currentUser?.steamUser.m_SteamID != Recipient || Battle != BattlePartyStatusMessage.CurrentBattle ||
                !System.Guid.TryParseExact(Selection, "N", out _) || sender == null ||
                !TogetherManager.players.Any(p => p.IsUser(sender.steamUser))) return;
            if (Step != AllyCastStep.Inspect && Step != AllyCastStep.InspectItem && Step != AllyCastStep.Targets && !System.Guid.TryParseExact(Attempt, "N", out _)) return;
            AllyCastSession.Receive(sender.steamUser.m_SteamID, this);
        }
    }
}
