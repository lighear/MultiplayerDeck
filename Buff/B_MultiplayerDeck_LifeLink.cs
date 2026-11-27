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
    public class B_MultiplayerDeck_LifeLink : Buff
    {
        public override void Init()
        {
            base.Init();
            this.PlusPerStat.MaxHP = (TogetherManager.players.Count - 1) * 100;
        }

        public override void BuffOneAwake()
        {
            base.BuffOneAwake();
            this.PlusPerStat.MaxHP = (TogetherManager.players.Count - 1) * 100;
            var session = EnemyCombatSession.Current;
            if (session != null) session.InitializingHealth = true;
            try { this.BChar.HP = this.BChar.GetStat.maxhp; }
            finally { if (session != null) session.InitializingHealth = false; }
        }

    }
}
