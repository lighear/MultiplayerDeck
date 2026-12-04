using ChronoArkMod;
using ChronoArkMod.Plugin;
using System;
using System.Collections.Generic;

namespace MultiplayerDeck
{
    public class MultiplayerDeck_ModDefinition : ModDefinition
    {
        private static readonly BattleSyncPassive BattleSync = new BattleSyncPassive();

        public override Type ModItemKeysType => typeof(ModItemKeys);
        public override IEnumerable<Type> ExtraSaveType => new[] { typeof(BossEventProgress), typeof(BountyTicket), typeof(FusionBook) };

        public override List<object> BattleSystem_ModIReturn(Type type)
        {
            if (!MultiplayerDeck_Plugin.IsMultiplayer)
            {
                return base.BattleSystem_ModIReturn();
            }

            List<object> list = new List<object>();
            if (type == typeof(IP_EnemyAwake) || type == typeof(IP_PlayerTurn) || type == typeof(IP_ParticleOut_After_Global) || type == typeof(IP_BattleStart_Ones))
            {
                list.Add(BattleSync);
            }
            return list;
        }
    }
}
