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
            // An enemy is still being constructed. HPChange listeners such as Shiranui's
            // acquire their AI later and must only observe changes after initialization.
            BChar.Info.Hp = BChar.GetStat.maxhp;
        }

    }
}
