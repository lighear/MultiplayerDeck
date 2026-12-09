using MultiplayerDeck.Network;
using MultiplayerDeck.Network.Messages;
using UnityEngine;
using UnityEngine.UI;
using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using GameDataEditor;
using I2.Loc;
using DarkTonic.MasterAudio;
using ChronoArkMod;
using ChronoArkMod.Plugin;
using ChronoArkMod.Template;
using Debug = UnityEngine.Debug;
namespace MultiplayerDeck
{
	/// <summary>
	/// 生命链接
	/// </summary>
    public class B_MultiplayerDeck_LifeLink : Buff, IP_DamageTake
    {
        public override void Init()
        {
            base.Init();
            int extraPlayers = Mathf.Clamp(TogetherManager.players.Count - 1, 0, 3);
            PlusPerStat.MaxHP = ((1 << extraPlayers) - 1) * 100;
            PlusPerStat.Damage = BattleSyncManager.Instance.battleStartDeckManager.HigherEnemyAttack ? extraPlayers * 10 : 0;
        }

        public override void BuffOneAwake()
        {
            base.BuffOneAwake();
            // An enemy is still being constructed. HPChange listeners such as Shiranui's
            // acquire their AI later and must only observe changes after initialization.
            BChar.Info.Hp = BChar.GetStat.maxhp;
        }

        public void DamageTake(BattleChar User, int Dmg, bool Cri, ref bool resist, bool NODEF = false, bool NOEFFECT = false, BattleChar Target = null)
        {
            if (Target == BChar) WildernessTyrantSync.Record(Target, Dmg);
        }

    }
}
