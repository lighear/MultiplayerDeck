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
            PlusPerStat.MaxHP = HealthBonus(TogetherManager.players.Count, BattleSyncManager.Instance.battleStartDeckManager.HigherEnemyHealth);
        }

        public override void BuffOneAwake()
        {
            base.BuffOneAwake();
            // An enemy is still being constructed. HPChange listeners such as Shiranui's
            // acquire their AI later and must only observe changes after initialization.
            BChar.Info.Hp = BChar.GetStat.maxhp;
        }

        internal static int HealthBonus(int players, bool higher)
        {
            int extraPlayers = Mathf.Clamp(players - 1, 0, 3);
            return (higher ? (1 << extraPlayers) - 1 : extraPlayers) * 100;
        }

        public void DamageTake(BattleChar User, int Dmg, bool Cri, ref bool resist, bool NODEF = false, bool NOEFFECT = false, BattleChar Target = null)
        {
            if (Target != BChar || Target.Info.KeyData != GDEItemKeys.Enemy_SR_Shotgun || Dmg <= 0) return;
            EnemyCombatSession.Current?.RecordTyrantDamage(Target, Dmg);
        }

    }
}
