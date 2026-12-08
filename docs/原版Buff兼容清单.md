# 原版敌方 Buff 兼容清单

当前安装版本包含 619 个原版 Buff 数据键。其中 245 项支持玩家对敌人施加真实效果，20 项也支持敌人对敌人施加，由房主判定。友方目标由各自的游戏处理。

每层通常按本机时间轴自然到期，敌人的「不屈意志」按房主的回合到期。驱散和特殊消层按施加编号传递，同名敌人按出生次序区分。

表中「仅本机」描述 Buff 实例的归属。原版首领还会用隐藏被动切换阶段。已适配的触发条件由房主确认，客机在自己的被动上执行相应阶段效果，具体见项目 README 的敌人同步说明。

| 简体中文名 | 游戏数据键 | 联机行为 | 判定依据 |
| --- | --- | --- | --- |
| 燃烧的木桩 | `B_AllyDoll_Hp0Effect` | 仅本机 | 保留原版事件 Awake、Del、SKillUseHand_Team |
| （未命名） | `B_AlphaBullet` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 严重失血 | `B_Animatronics_1_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Healed） |
| 防御力减少 | `B_Animatronics_T_0` | 玩家或敌人施加共享 | 数据或纯属性效果；各端独立计时 |
| 钝化 | `B_Armor_0_T` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Armor_0_T |
| （未命名） | `B_Armor_P_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 坚固的盾牌 | `B_Armor_P_1` | 玩家或敌人施加共享 | 「发现危险生物」和「血雾诅咒」的盾牌分支对全队生效，任一端触发原版破盾时按敌人编号解除 |
| 暗杀者符咒 | `B_AssassinsTalisman` | 仅本机 | 保留原版事件 DamageTake |
| （未命名） | `B_Azar_10_T` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Azar_10_T |
| 海市蜃楼 | `B_Azar_10_T_1` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Azar_10_T_1 |
| 光辉剑气 | `B_Azar_11_T` | 仅本机 | 保留原版事件 FixedUpdate |
| 以气御剑 | `B_Azar_12_T` | 仅本机 | 保留原版事件 Effect、SkillUseTeam_Target |
| 无限之剑 | `B_Azar_9_T` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Azar_9_T |
| 幻影剑 | `B_Azar_P_0` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Azar_P_0 |
| 幻影集结 | `B_Azar_T_1` | 仅本机 | 保留原版事件 Turn |
| 剑幕 | `B_Azar_T_4` | 仅本机 | 保留原版事件 Hit |
| 以气御剑 | `B_Azar_T_6` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 炫光气球 | `B_Ballon_P` | 仅本机 | 依赖专用基类 B_BoomBallon_P |
| 防御力增加 | `B_Ballon_P_0` | 玩家或敌人施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 墨水保护罩 | `B_BarrierInk` | 仅本机 | 依赖原版脚本成员 Buff::BChar |
| 所受伤害增加 | `B_BlackJack_BlockDamage` | 玩家或敌人施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 红刺 | `B_Blade_0` | 仅本机 | 保留原版事件 Hit |
| 恐惧 | `B_Blade_1` | 仅本机 | 保留原版事件 FixedUpdate、SelfdestroyPlus |
| 忍耐 | `B_Blade_2` | 仅本机 | 保留原版事件 Hit |
| 空包弹 | `B_BlankBullet` | 仅本机 | 保留原版事件 FixedUpdate |
| 减益抵抗 | `B_Blockdebuff` | 共享 | 敌方获得的层数由房主同步，任一队触发抵抗时全房扣一层。 |
| 分担伤害（血雾） | `B_BloodyMist_ShareDamage` | 仅本机 | 原版在本队成员之间建立伤害分担关系，随三级血雾分支在各队独立建立 |
| （未命名） | `B_BloodyMist_ShareDamage_Ally` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 蓝色筹码 | `B_BlueChip_CasinoDLC` | 玩家或敌人施加共享 | 数据或纯属性效果；各端独立计时 |
| 灼伤 | `B_BombClown_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 爆炸气球 | `B_BoomBalloon_P` | 仅本机 | 保留原版事件 BallonInit、DelayEnable、Enable、FixedUpdate、HPChange、SkillUseAfter |
| 速度增加 | `B_BoomBalloon_P_0` | 仅本机 | 保留原版事件 FixedUpdate |
| 能力值减少 | `B_Boss_Reaper_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_Boss_Reaper_2_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 死刑宣判强化 | `B_Boss_Reaper_P_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 枯枝 | `B_branche` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 光辉盾牌 | `B_BrightShield` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 折断的弓箭 | `B_BrokenArrow` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 兔子发箍 | `B_BunnyHeadband_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 下一个出手的技能伤害增加 | `B_BunnyHeadband_Damage` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 保护罩 | `B_BunnyHeadband_Sheild` | 仅本机 | 依赖原版脚本成员 Buff::BarrierHP |
| 激怒 | `B_Butler_T_1` | 仅本机 | 保留原版事件 SkillUse、Turn1 |
| 影子帷幕 | `B_CamouflageCloak` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Dodge） |
| 赌神对决 | `B_CasinoGame` | 仅本机 | 保留原版事件 .cctor、AddPlusExtend、AfterCantDraw、Awake、BlackJack_EnemyTurn、BlackJack_Start、ChangeCantDraw、CheckTotalNumber、CheckWin、CloseUI、Co_TextOut、DeleteExtended、Discard、Draw、EnemyBust、FindFunctionCardMaster、FixedUpdate、PlayerBust、PlayerBust_Check、PlayerDraw、PlayerLost、PlayerWin、PotionUse、SKillUseHand_Team、SelfdestroyPlus、SomeOneDead、SomeOneDead_Check、TextOut、TextOut_NoDealy、TurnBackCard、UsedDeckToDeck、get_EnemyApCount、get_EnemyTurn、get_PlayerApCount、get_PlayerTurn、get_UsedHitNum、set_EnemyApCount、set_EnemyTurn、set_PlayerApCount、set_PlayerTurn、set_UsedHitNum |
| 防御力增加 | `B_ClownSuit_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 攻击力增加 | `B_ClownSuit_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 干扰抵抗 | `B_Common_CCRsis` | 玩家或敌人施加共享 | 数据或纯属性效果；各端独立计时 |
| 受保护！ | `B_Common_Protection` | 仅本机 | 保留原版事件 Awake、FixedUpdate、Targeted |
| 受保护！ | `B_Common_Protection_Enemy` | 仅本机 | 保留原版事件 Awake、FixedUpdate、Targeted |
| 眩晕 | `B_Common_Rest` | 玩家施加共享 | 各端独立结束眩晕，后续控制抵抗由房主施加 |
| 幻痛 | `B_Control_10_S` | 仅本机 | 保留原版事件 FixedUpdate、SelfdestroyPlus |
| （未命名） | `B_Control_10_T` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 特洛伊木马 | `B_Control_11_T` | 仅本机 | 保留原版事件 SpecialEnemyTargetSelect |
| 保护罩 | `B_Control_12_0_T` | 仅本机 | 护盾有独立的剩余吸收量 |
| 受到暴击率增加 | `B_Control_2_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 仇恨 | `B_Control_2_T` | 仅本机 | 依赖专用基类 B_Taunt |
| 冷静 | `B_Control_4_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 催眠 | `B_Control_6_T` | 玩家施加共享 | 受伤驱散按层同步，解除后的控制抵抗由房主施加 |
| 精神创伤 | `B_Control_8_T` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 联合意志 | `B_Control_9_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 洞察 | `B_Control_P` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 闪耀的十字架 | `B_Crossoflight` | 仅本机 | 保留原版事件 CanSkillBuffAdd、FixedUpdate |
| 诅咒：凶残的 | `B_CursedMob_0` | 房主选定 | 各端按房主的敌人编号与诅咒键初始化，解咒同步，各队独立结算原版效果与掉落 |
| 诅咒：巨大的 | `B_CursedMob_1` | 房主选定 | 各端按房主的敌人编号与诅咒键初始化，解咒同步，各队独立结算原版效果与掉落 |
| 诅咒：坚固的 | `B_CursedMob_2` | 房主选定 | 各端按房主的敌人编号与诅咒键初始化，解咒同步，各队独立结算原版效果与掉落 |
| 诅咒：恐怖的 | `B_CursedMob_3` | 房主选定 | 各端按房主的敌人编号与诅咒键初始化，解咒同步，各队独立结算原版效果与掉落 |
| 诅咒：刽子手 | `B_CursedMob_4` | 房主选定 | 各端按房主的敌人编号与诅咒键初始化，解咒同步，各队独立结算原版效果与掉落 |
| 诅咒：无法停止的 | `B_CursedMob_5` | 房主选定 | 各端按房主的敌人编号与诅咒键初始化，解咒同步，各队独立结算原版效果与掉落 |
| 无视嘲讽 | `B_DarkCross` | 仅本机 | 保留原版事件 SkillUse |
| 死亡之路 | `B_Deathbringer_0_T` | 仅本机 | 保留原版事件 DamageChange、FixedUpdate |
| 重伤 | `B_DeepWound` | 仅本机 | 保留原版事件 Draw |
| 保护 | `B_DefultSkill_2_T` | 仅本机 | 依赖原版脚本成员 Buff::BarrierHP |
| 恶魔猎人 | `B_DemonHunter` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 三叠草刺猬 | `B_Dochi` | 仅本机 | 保留原版事件 Hit |
| 攻击力、闪避率增加 | `B_DochiHat` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 灾难一击 | `B_DolorousStroke` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（AttackEffect、Hit） |
| 舞动的草叶&a | `B_DorchiX_0_T` | 仅本机 | 保留原版事件 Damage、Damagecoru、NameExtended、SKillUseHand_Team |
| 剑之庇护 | `B_DorchiX_Barrier` | 仅本机 | 保留原版事件 HPChange、IP_PlayerTurn.Turn、TurnEnd |
| 保护舞动的草叶 | `B_DorchiX_Lucy_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 荆棘铠甲 | `B_DorchiX_P` | 仅本机 | 保留原版事件 DamageTake |
| 双管霰弹枪 | `B_DoubleBarrel` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 不屈 | `B_DuelistWill` | 房主结算 | 首次致死保留 1 HP，全队同步转为「不屈意志」 |
| 不屈意志 | `B_DuelistWill_0` | 房主结算 | 保护期间可多次保留 1 HP，房主的原版回合计时到期后全队解除 |
| 防御力弱化 | `B_EnAddDebuff` | 玩家或敌人施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| 痛苦 | `B_EnAddPain` | 玩家或敌人施加共享 | 房主按层结算持续伤害或治疗 |
| 死神 | `B_Enemy_Boss_Reaper_P` | 仅本机 | 保留原版事件 BattleStart、FixedUpdate |
| 死亡标记 | `B_Enemy_Boss_Reaper_P_0` | 仅本机 | 保留原版事件 Awake、Hit、Input |
| （未命名） | `B_Enemy_Boss_TheLight_P` | 仅本机 | 保留原版事件 Turn1、TurnEnd |
| 嘲讽 | `B_EnemyTaunt` | 玩家或敌人施加共享 | 数据或纯属性效果；各端独立计时 |
| 火焰印记 | `B_FanaticBoss_3_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 灼伤 | `B_FanaticBoss_3_T_1` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 神圣庇护 | `B_FanaticBoss_BonusEffect` | 仅本机 | 保留原版事件 DamageTake、Del |
| 永恒火花 | `B_FanaticBoss_Fire` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| （未命名） | `B_FanaticBoss_FireHide` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_FanaticBoss_Phase2` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 燃烧的羽毛 | `B_Featheroflife` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 灼伤 | `B_FlameBullet` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 闪避率减少！ | `B_Fugitive_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 折断 | `B_Fugitive_1_T` | 仅本机 | 保留原版事件 Damage、FixedUpdate、SKillUseHand_Team |
| 幽灵小姐 | `B_Ghost_P` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Ghost_P |
| 幽灵硬币的诅咒 | `B_GhostCoin` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 金苹果 | `B_GoldenApple` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| （未命名） | `B_Golem_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 粉碎强化 | `B_Golem_S_0` | 仅本机 | 保留原版事件 SkillUse、Turn |
| 石魔核反应堆 | `B_GolemRelic` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 精灵的弱点 | `B_Guard_P` | 仅本机 | 保留原版事件 Buffadded、Damage、FixedUpdate |
| 攻击力、治疗力减少 | `B_GuitarList_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 攻击力、命中率增加 | `B_GuitarList_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 闪避率减少 | `B_GuitarList_2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 乐师 | `B_GuitarList_P_0` | 仅本机 | 保留原版事件 FixedUpdate |
| 攻击力增加 | `B_GuitarList_P_1` | 玩家或敌人施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 锁定 | `B_GummanBoss_0_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| 失明 | `B_Gunman_3_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Healed） |
| 免疫伤害 | `B_GunmanBoss_Phase2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 攻击力增加 | `B_Gunner_0_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 防御力减少 | `B_Gunner_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 破绽 | `B_Gunner_1_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| 回血气球 | `B_HealBallon_P` | 仅本机 | 依赖专用基类 B_BoomBallon_P |
| 攻击力增加 | `B_HealBallon_P_0` | 玩家或敌人施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 闪避率减少 | `B_Hein_10_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 暴走 | `B_Hein_6_S` | 仅本机 | 保留原版事件 SKillUseHand_Team、UseSkillBuff |
| 饥渴 | `B_Hein_7_S` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `B_Hein_8` | 仅本机 | 单次伤害临时免死；按该次伤害的不可致死标志结算 |
| 防御力减少 | `B_Hein_MainDebuff` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 弱点识破 | `B_Hein_T_2` | 玩家施加共享 | 命中消层，施加端提供防御修正 |
| 恐惧 | `B_Hein_T_4` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 复仇 | `B_Hein_T_5` | 仅本机 | 保留原版事件 DamageTake |
| 闪避率增加 | `B_HerbBuff` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 残暴 | `B_Horse_0_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 猎人的嗅觉 | `B_HuntersNose` | 仅本机 | 保留原版事件 SkillUseAfter |
| 猎人的嗅觉 | `B_HuntersNose_0` | 仅本机 | 保留原版事件 CanSkillBuffAdd、Del、SkillUseAfter |
| 催眠小丑 | `B_HypnosisClown_P` | 仅本机 | 保留原版事件 FixedUpdate、Turn |
| 冰霜 | `B_Ilya_4_T` | 玩家施加共享 | 施加减益的一端触发冰霜，远端施加者攻击取自对应层 |
| 伊利亚的守护 | `B_Ilya_6_T` | 仅本机 | 保留原版事件 Dodge、Hit |
| 万雷 | `B_Ilya_7_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_Ilya_8_lucy` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_Ilya_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 痛苦、弱化成功率增加 | `B_Joey_10_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 最大体力值增加 | `B_Joey_12_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 防护气体 | `B_Joey_4_T_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 生命领域 | `B_Joey_6_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 持续治疗 | `B_Joey_7_2_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 化学武器 | `B_Joey_T_0` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 生机焕发 | `B_Joey_T_1` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 中毒 | `B_Joey_T_2` | 玩家或敌人施加共享 | 房主按层结算持续伤害或治疗 |
| 治疗蒸汽 | `B_Joey_T_3` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 抵抗力上升！ | `B_Joey_T_7` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 虚弱 | `B_Joey_T_8` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_Joker_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 手铐魔术 | `B_Joker_P` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `B_Joker_P_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 被遗忘的王的装备 | `B_KingEquip_0` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 腐烂的食物 | `B_KitchenMaid_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| （未命名） | `B_KitchenMaid_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 最后的抵抗 | `B_LastResistance` | 房主结算 | 首次致死保留 1 HP，并在全队消耗该敌人的一次免死 |
| 最后的抵抗 | `B_LastStand` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 光辉剑气 | `B_LBossFirst_1_T` | 仅本机 | 保留原版事件 Turn |
| 超·幻影剑虚弱 | `B_LBossFirst_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 深度刺伤 | `B_LBossFirst_DotDebuff` | 仅本机 | 保留原版事件 Damage、FixedUpdate、SKillUseHand_Team |
| ？？？？ | `B_LBossFirst_OnlyDefeat` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_LBossFirst_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_LBossFirst_P_Blast` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 超·雷霆剑 | `B_LBossFirst_P_Blast_buff` | 仅本机 | 保留原版事件 Del、SKillUseHand_Team |
| （未命名） | `B_LBossFirst_P_Sword` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 抵抗 | `B_LBossFirst_Phase1EndBarriar` | 仅本机 | 保留原版事件 HPChange、Turn、get_MainB |
| 斗志 | `B_LBossFirst_Phase2Change` | 仅本机 | 保留原版事件 EnemyNewTurn、HPChange |
| 能力值减少 | `B_LBossFirst_Phase3_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_LBossFirst_Phase3_0_T_2` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 超·流星剑 | `B_LBossFirst_Phase3_AttackBuff` | 仅本机 | 保留原版事件 Attack、SKillUseHand_Team |
| 超·剑幕保护 | `B_LBossFirst_Phase3_Main` | 仅本机 | 保留原版事件 CleanupLeftoverSummons、DestroySummon1BuffSelect、DestroySummon1BuffSelect_Del、FixedUpdate、SwordShield、TurnEnd、TurnEndBuffSelect |
| 超·剑幕：爆发 | `B_LBossFirst_Phase3_Summon_D_AllDamage_T` | 仅本机 | 依赖原版脚本成员 System.Collections.Generic.List`1<BattleChar>::get_Item |
| 超·剑幕：爆发 | `B_LBossFirst_Phase3_Summon_D_AllDamage_T_0` | 仅本机 | 保留原版事件 Dead、Del |
| 超·剑幕：最后的抵抗 | `B_LBossFirst_Phase3_Summon_D_Laststand_T` | 仅本机 | 依赖原版脚本成员 System.Collections.Generic.List`1<BattleChar>::get_Item |
| 超·剑幕：眩晕 | `B_LBossFirst_Phase3_Summon_D_Stun_T` | 仅本机 | 依赖原版脚本成员 System.Collections.Generic.List`1<BattleChar>::get_Item |
| 超·剑幕：眩晕 | `B_LBossFirst_Phase3_Summon_D_Stun_T_0` | 仅本机 | 保留原版事件 Dead |
| 超·剑幕：闪电 | `B_LBossFirst_Phase3_Summon_D_TargetDamage_T` | 仅本机 | 依赖原版脚本成员 System.Collections.Generic.List`1<BattleChar>::get_Item |
| 超·剑幕：闪电 | `B_LBossFirst_Phase3_Summon_D_TargetDamage_T_0` | 仅本机 | 保留原版事件 DamageTake、DeadAfter |
| 超·剑幕：删除技能 | `B_LBossFirst_Phase3_Summon_D_WasteSkill_T` | 仅本机 | 依赖原版脚本成员 System.Collections.Generic.List`1<BattleChar>::get_Item |
| 超·剑幕：删除技能 | `B_LBossFirst_Phase3_Summon_D_WasteSkill_T_0` | 仅本机 | 保留原版事件 Dead |
| 超·剑幕 | `B_LBossFirst_Phase3_Summon_P` | 仅本机 | 保留原版事件 Dead、Summon |
| 超·剑幕重生 | `B_LBossFirst_Phase3_Summon_Revive` | 仅本机 | 保留原版事件 Del、HalfHP、LastCheck、NowPosSummon、SKillUseHand_Team、SkillUseBasicSkill |
| 荆棘剑幕 | `B_LBossFirst_Phase3_Summon_T_Counter_T` | 仅本机 | 保留原版事件 Turn |
| 荆棘剑幕 | `B_LBossFirst_Phase3_Summon_T_Counter_T_0` | 仅本机 | 保留原版事件 DamageTake |
| 放逐牌库 | `B_LBossFirst_Phase3_Summon_T_DeckExept_T` | 仅本机 | 保留原版事件 Del、DrawInput、Turn、Turns |
| 耀眼身姿 | `B_LBossFirst_Phase3_Summon_T_HealStun_T` | 仅本机 | 保留原版事件 Del、Turn1 |
| 耀眼身姿 | `B_LBossFirst_Phase3_Summon_T_HealStun_T_0` | 仅本机 | 保留原版事件 Healed |
| 强化剑幕 | `B_LBossFirst_Phase3_Summon_T_Shield_T` | 仅本机 | 保留原版事件 Turn |
| 强制循环 | `B_LBossFirst_Phase3_Summon_T_WasteSkill_T` | 仅本机 | 保留原版事件 Turn |
| 超·幻影剑 | `B_LBossFirst_Summons_0` | 仅本机 | 保留原版事件 .cctor、AttackEffect、Buffadded、Del、FieldBuffReturn、FixedUpdate、SelectEffect、SkillUseAfter、SwordBuff_Del、Target |
| 超·幻影剑：强制循环 | `B_LBossFirst_Summons_AttackExchange` | 仅本机 | 保留原版事件 SkillUse |
| 超·幻影剑·封印 | `B_LBossFirst_Summons_CantDraw` | 仅本机 | 保留原版事件 Awake、FixedUpdate |
| 超·幻影剑·封印 | `B_LBossFirst_Summons_CantDraw_Lucy` | 仅本机 | 保留原版事件 FixedUpdate |
| 超·幻影剑：治疗干扰 | `B_LBossFirst_Summons_CantHeal` | 仅本机 | 保留原版事件 FixedUpdate |
| 无法恢复 | `B_LBossFirst_Summons_CantHeal_Taget` | 仅本机 | 保留原版事件 FixedUpdate、Resist |
| 超·幻影剑：无法行动 | `B_LBossFirst_Summons_CC` | 仅本机 | 保留原版事件 FixedUpdate |
| 无法行动 | `B_LBossFirst_Summons_CC_Taget` | 仅本机 | 保留原版事件 FixedUpdate、Resist |
| 超·幻影剑：倒计时 | `B_LBossFirst_Summons_CountUp` | 仅本机 | 保留原版事件 FixedUpdate |
| 超·幻影剑：痛苦免疫 | `B_LBossFirst_Summons_DotImmun` | 仅本机 | 保留原版事件 FixedUpdate |
| 超·幻影剑：痛苦免疫 | `B_LBossFirst_Summons_DotImmun_Ally` | 仅本机 | 保留原版事件 DamageTakeChange、FixedUpdate |
| 超·幻影剑：上面费用增加 | `B_LBossFirst_Summons_GuardCostUP` | 仅本机 | 保留原版事件 FixedUpdate |
| 超·幻影剑：压制 | `B_LBossFirst_Summons_ManaUp` | 仅本机 | 保留原版事件 FixedUpdate |
| 超·幻影剑：坚韧 | `B_LBossFirst_Summons_Taunt` | 仅本机 | 保留原版事件 DeadAfter、FixedUpdate |
| 防御力增加 | `B_LBossFirst_Summons_Taunt_Shield` | 仅本机 | 保留原版事件 FixedUpdate |
| 暴击率增加 | `B_Leryn_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 莫比乌斯之环 | `B_Leryn_10_Rare` | 仅本机 | 保留原版事件 FixedUpdate、TurnEnd |
| 半球 | `B_Leryn_11_Rare` | 仅本机 | 保留原版事件 Addbuff、HPChange |
| 八角螺旋 | `B_Leryn_6` | 玩家施加共享 | 各队按自己的抽牌和手牌数触发，远端伤害按施加者记录的治疗力计算 |
| 加速式 | `B_Leryn_8` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 循环曲线 | `B_Leryn_9` | 玩家施加共享 | 命中端按自己的手牌数触发原版抽牌与自动弃置 |
| 防御力减少 | `B_Lian_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 防御力减少 | `B_Lian_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 戒备 | `B_Lian_10_S` | 仅本机 | 保留原版事件 Targeted |
| 路障 | `B_Lian_11_T` | 仅本机 | 保留原版事件 DamageChange |
| 受保护！ | `B_Lian_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 防御力增加 | `B_Lian_3_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 暴击伤害增加 | `B_Lian_4_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_Lian_5_T` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 势不可挡 | `B_Lian_6_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 格挡 | `B_Lian_P_0` | 仅本机 | 保留原版事件 Counter、Dodge、Hit、ParrySkill、StrengthOff、Targeted、TurnEnd、WeakEnd |
| （未命名） | `B_Lian_P_0_NoApBonus_Ver` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 所受伤害减少 | `B_Lian_P_1` | 仅本机 | 保留原版事件 DamageTake、Destroy |
| 格挡成功 | `B_Lian_P_2` | 仅本机 | 保留原版事件 Turn |
| 嘲讽 | `B_Lian_Taunt` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 增加最大法力值 | `B_Lucy_10` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 魔法抽牌 | `B_Lucy_11` | 仅本机 | 保留原版事件 Draw |
| 暗黑形态 | `B_Lucy_17_T` | 仅本机 | 依赖专用基类 LucyBuff |
| 眼睛进水 | `B_Lucy_30_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 恼火 | `B_Lucy_30_2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 浸湿 | `B_Lucy_30_3` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 冲浪 | `B_Lucy_31` | 仅本机 | 保留原版事件 Attacks、Draw、Input、_Del |
| 埋沙 | `B_Lucy_32` | 仅本机 | 保留原版事件 BeforeHit |
| 集中射击！ | `B_Lucy_33_SwimDLC` | 仅本机 | 保留原版事件 Buffadded |
| 浸湿 | `B_Lucy_33_SwimDLC_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 自动蓄力 | `B_Lucy_9` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 迅捷位移 | `B_LucyC_1_T` | 仅本机 | 保留原版事件 Ienum、Ienum2、TurnEnd、TurnEndButtonEnemy |
| 放风筝 | `B_LucyC_4_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 深呼吸 | `B_LucyC_5_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 乘胜追击 | `B_LucyC_7_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 增加抽牌数 | `B_LucyD_1_T` | 仅本机 | 保留原版事件 DrawNumChange、Turn1 |
| 累了… | `B_LucyD_14` | 仅本机 | 保留原版事件 Turn |
| 增加换牌次数 | `B_LucyD_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 睡觉 | `B_LucyD_21_SwimDLC` | 仅本机 | 保留原版事件 Awake、Draw、Turn |
| 赌徒的怀表 | `B_LucysClosk_CasinoDLC` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 赌徒的帽子 | `B_LucysHat_CasinoDLC ` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 恐惧 | `B_LucyStory_Witch_Afraid` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_LucyStory_Witch_HeinBuff` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 魔法草莓 | `B_MagicBerry` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 法术灯 | `B_Magiclamp` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Magiclamp |
| 流血 | `B_Maid_T_1` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| （未命名） | `B_Markofdeath` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_MBoss_P_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 所受治疗量减少 | `B_MBoss2_0_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 攻击力减少 | `B_MBoss2_0_3_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 攻击力提升 | `B_MBoss2_1_0_B` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 追随者 | `B_MBoss2_1_0_P` | 仅本机 | 保留原版事件 TurnEnd |
| 头晕目眩 | `B_MBoss2_1_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 快速旋转的齿轮 | `B_MBoss2_1_1_P` | 仅本机 | 保留原版事件 Dead |
| 闪避率减少 | `B_MBoss2_1_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 快速旋转 | `B_MBoss2_1_2` | 仅本机 | 依赖专用基类 LucyBuff |
| 贮藏法力值 | `B_MBoss2_1_2_T` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_MBoss2_1_2_T |
| 流血 | `B_MBoss2_1_4_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 快速旋转 | `B_MBoss2_1_6_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 时空扭曲 | `B_MBoss2_1_P` | 仅本机 | 保留原版事件 BattleStart、FixedUpdate、SkillUse、Turn、TurnEndButtonEnemy |
| 时间增幅 | `B_Mboss2_1_P2` | 仅本机 | 保留原版事件 After、DeadAfter、FixedUpdate、SkillUsePlayer_Buff、Turn1 |
| 时间过载 | `B_Mboss2_1_P3` | 仅本机 | 保留原版事件 FixedUpdate |
| 烈焰箭 | `B_Mement_0_S` | 仅本机 | 保留原版事件 FixedUpdate |
| 灼伤 | `B_Mement_0_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 无视嘲讽 | `B_Mement_1_0_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 固定能力费用减少 | `B_Mement_2_S` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `B_Mement_2_S_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 弱点追踪 | `B_Mement_5` | 仅本机 | 保留原版事件 FixedUpdate |
| 制作箭矢 | `B_Mement_LucyDraw_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_Mement_P_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 补充箭矢 | `B_Mement_P_S` | 仅本机 | 依赖原版脚本成员 BattleTeam::LucyAlly |
| 海市蜃楼 | `B_Mement_R0_T1` | 仅本机 | 保留原版事件 Delay、SkillUse |
| 防御力减少！ | `B_MissChain_0_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| 火焰屏障 | `B_MissChain_1_T` | 仅本机 | 保留原版事件 Hit |
| 铠甲解体 | `B_MissChain_13_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| 回击 | `B_MissChain_2_T` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_MissChain_2_T |
| 燃烧 | `B_MissChain_P` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 濒死免疫 | `B_MissChain_S_3` | 仅本机 | 保留原版事件 HPChange |
| 诱发噪音 | `B_MissChain_S_3_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 反击！ | `B_MissChain_S_7` | 仅本机 | 保留原版事件 Dodge、Hit |
| 稳定 | `B_MissChain_S_8` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 闪避率减少 | `B_MissChain_T_4` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 掉以轻心！ | `B_MissChain_T_5` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 痛苦的灼伤 | `B_MissChain_T_8` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 完美防御！ | `B_MissChian_1_0_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| （未命名） | `B_MistTotem` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 下一次所受伤害增加 | `B_Momori_0` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（DamageTake） |
| 桃梨☆乱斗！ | `B_Momori_5_S` | 仅本机 | 保留原版事件 Attacks、SKillUseHand_Team |
| 桃梨☆目标 | `B_Momori_5_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 发现强敌♡ | `B_Momori_6_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 嘻嘻♡ | `B_Momori_7_S` | 仅本机 | 保留原版事件 DamageTakeChange |
| 小样儿！ | `B_Momori_7_T` | 仅本机 | 依赖专用基类 B_Taunt |
| 霸体 | `B_Momori_8` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `B_Momori_P_NoDead` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_Morph` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_Morph_1` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 魔法药水 | `B_MPPotion` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 濒死状态 | `B_Neardeath` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 黑曜石 | `B_Obsidian` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 处决者的标志 | `B_OrderofHonor` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| （未命名） | `B_OrderofHonor_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 靶子射击 | `B_Outlaw` | 仅本机 | 保留原版事件 Dead、SKillUseHand_Team |
| 因地制宜 | `B_Outlaw_P_0` | 仅本机 | 保留原版事件 DamageTake |
| 掩蔽 | `B_Outlaw_P_1` | 仅本机 | 保留原版事件 TurnEnd |
| 攻击力增加 | `B_Outlaw_P_2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 深度灼伤 | `B_ParosWitch_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 保护友军 | `B_Pharos_Tanker_P_0` | 仅本机 | 保留原版事件 BattleStart、TurnUpdate |
| 受保护 | `B_Pharos_Tanker_P_1` | 仅本机 | 保留原版事件 FixedUpdate |
| 受到暴击的概率增加 | `B_PharosAssassin_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 剧毒 | `B_PharosAssassin_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 追踪 | `B_PharosDPS_T_0` | 仅本机 | 依赖原版脚本成员 SaveManager::get_Difficalty |
| 防御力减少！ | `B_PharosDPS_T_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 持续治疗 | `B_PharosHealer_T_0` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 所受恢复量减少！ | `B_PharosHighPriest_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 所受伤害增加 | `B_PharosHighPriest_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 精神错乱 | `B_PharosHighPriest_1_T_1` | 仅本机 | 保留原版事件 AllyAttack、Turn1 |
| 灼伤 | `B_Phoenix_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| （未命名） | `B_Phoenix_10_1` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 看什么看？ | `B_Phoenix_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 被攻击概率减少 | `B_Phoenix_3_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （自称）传说中的凤凰 | `B_Phoenix_4_0_T` | 仅本机 | 保留原版事件 DamageTake |
| 不死领域 | `B_Phoenix_4_S` | 仅本机 | 保留原版事件 FixedUpdate |
| 不死 | `B_Phoenix_4_T` | 仅本机 | 保留原版事件 Awake、FixedUpdate、HPChange |
| （未命名） | `B_Phoenix_5_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 休息中… | `B_Phoenix_6_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 惊慌失措 | `B_Phoenix_7_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 抵抗 | `B_Phoenix_Ex_0` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 好饿呀… | `B_Phoenix_P` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 为什么我要挨打？ | `B_Phoenix_P_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 折断 | `B_Pierrot_Axe_0_T` | 仅本机 | 保留原版事件 Damage、FixedUpdate、SKillUseHand_Team |
| 印记 | `B_Pierrot_Bat_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 抵抗力减少 | `B_Pierrot_Bat_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 撕碎目标 | `B_Pierrot_Bat_2_S` | 仅本机 | 保留原版事件 SkillUse、Turn |
| 闪避率减少 | `B_Pierrot_Bat_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 美味爆米花 | `B_PopcornGirl_1_0` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 美味爆米花 | `B_PopcornGirl_1_1` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 香辣味爆米花 | `B_PopcornGirl_3` | 仅本机 | 保留原版事件 TurnEnd |
| 预热 | `B_PopcornGirl_4` | 仅本机 | 保留原版事件 FixedUpdate、TurnEnd |
| 保护罩 | `B_PopcornGirl_Lucy_1` | 仅本机 | 依赖原版脚本成员 Buff::BarrierHP |
| 焦糖味爆米花！ | `B_PopcornGirl_Lucy_2` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 爆米花少女 | `B_PopcornGirl_P` | 仅本机 | 保留原版事件 DamageTake、FixedUpdate、SkillUse |
| 能量饮料 | `B_Potion_Enegy_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 能量饮料副作用 | `B_Potion_Enegy_T2` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 圣水 | `B_Potion_holywater` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 酸性药水 | `B_Potion_Poison` | 玩家或敌人施加共享 | 房主按层结算持续伤害或治疗 |
| 标记药水 - 痛苦 | `B_Potion_Target_0` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 标记药水 - 弱化 | `B_Potion_Target_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 标记药水 - 干扰 | `B_Potion_Target_2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 弱化药水 | `B_Potion_weak` | 玩家或敌人施加共享 | 数据或纯属性效果；各端独立计时 |
| 锅盖 | `B_PotLid` | 仅本机 | 依赖原版脚本成员 Buff::BarrierHP |
| 预见强化 | `B_Priest_1_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 守护天使 | `B_Priest_11_S` | 仅本机 | 保留原版事件 Turn1 |
| 保护罩 | `B_Priest_11_T_0` | 仅本机 | 依赖原版脚本成员 Buff::get_Usestate_L |
| 天使的祝福 | `B_Priest_11_T_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 防御力减少！ | `B_Priest_3_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 嘲讽 | `B_Priest_3_T_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 被攻击概率增加 | `B_Priest_4_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 被攻击概率减少 | `B_Priest_4_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 神的馈赠 | `B_Priest_5_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 保护罩 | `B_Priest_6_T` | 仅本机 | 护盾有独立的剩余吸收量 |
| 预见强化 | `B_Priest_8_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 天庭之翼 | `B_Priest_9_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 绝对防御 | `B_Prime_10_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（DamageTakeChange） |
| 闪避率减少！ | `B_Prime_11_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 所受恢复量增加 | `B_Prime_13_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 过热 | `B_Prime_3_T` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_Prime_3_T |
| 展开护盾 | `B_Prime_4_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 破坏武器 | `B_Prime_5_T` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 决斗 | `B_Prime_6_T` | 仅本机 | 依赖专用基类 B_Taunt |
| 屏障 | `B_Prime_P_0` | 仅本机 | 护盾有独立的剩余吸收量 |
| 痛苦 | `B_ProgramMaster_0_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 静止状态 | `B_ProgramMaster_1_Select_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 弱化 | `B_ProgramMaster_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_ProgramMaster_1_T2` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_ProgramMaster_1_T2 |
| 弱化 | `B_ProgramMaster_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 痛苦 | `B_ProgramMaster_4_T1` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 弱化 | `B_ProgramMaster_4_T2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 共享痛苦 | `B_ProgramMaster_LucyMain` | 仅本机 | 依赖专用基类 LucyBuff |
| （未命名） | `B_ProgramMaster_LucyMain_Ally` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_ProgramMaster2_NotDead` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_Public_12_S` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 治愈泉水 | `B_Public_23_T` | 仅本机 | 保留原版事件 SkillUse |
| 攻击力弱化 | `B_Public_26_T` | 玩家或敌人施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 保护体力极限 | `B_Public_30_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 必中 | `B_Public_31_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_Public_33_S` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 流血 | `B_Public_33_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 攻击力减少 | `B_Public_S_8` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 攻击！ | `B_Queen_0_T` | 仅本机 | 保留原版事件 AttackEffect |
| 解除武装 | `B_Queen_1_T` | 玩家施加共享 | 到期及死亡产牌在独立牌库归施加者，共享牌库由房主执行。 |
| 痛苦转换 | `B_Queen_10_T` | 仅本机 | 保留原版事件 DamageTake |
| 费用减少 | `B_Queen_13_T` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 治愈鞭痕 | `B_Queen_2_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 治愈鞭痕 | `B_Queen_3_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 闪避率减少 | `B_Queen_4_T` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 攻击力弱化 | `B_Queen_6_T` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 卉子的束缚 | `B_Queen_9_T` | 仅本机 | 保留原版事件 Healed |
| 追随者 | `B_Reaper_3` | 仅本机 | 保留原版事件 TurnEnd |
| 死神的轮盘 | `B_ReaperRoulette` | 仅本机 | 保留原版事件 CanSkillBuffAdd、SKillUseHand_Team |
| 红色筹码 | `B_RedChip_CasinoDLC` | 玩家或敌人施加共享 | 数据或纯属性效果；各端独立计时 |
| 烟雾弹 | `B_RedWing` | 仅本机 | 保留原版事件 Dodge |
| 不可名状的画 | `B_RemialPaint` | 仅本机 | 保留原版事件 FixedUpdate |
| 眩晕免疫 | `B_RemoveStun` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| （未命名） | `B_Replica` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 复仇者 | `B_Revenger` | 仅本机 | 保留原版事件 Dodge、Hit、Wait |
| 流血 | `B_S1_Carpenterdoll_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 嘎吱响的木关节 | `B_S1_Carpenterdoll_P` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 防御力减少 | `B_S1_Carpenterdoll_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_S2_MainBoss_0_Left_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_S2_MainBoss_0_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_S2_MainBoss_0_Right_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 反击 | `B_S2_MainBoss_1_0` | 仅本机 | 保留原版事件 Awake、Counter、Dodge、Hit、Wait |
| 共享体力值 | `B_S2_MainBoss_1_Left_P` | 仅本机 | 依赖专用基类 P_S2_MainBoss_1 |
| 红魔印记 | `B_S2_Mainboss_1_LeftDebuff` | 仅本机 | 保留原版事件 Damage、SKillUseHand_Team |
| 共享体力值 | `B_S2_MainBoss_1_Right_P` | 仅本机 | 依赖专用基类 P_S2_MainBoss_1 |
| 蓝魔印记 | `B_S2_Mainboss_1_RightDebuf` | 仅本机 | 依赖原版脚本成员 PlusMP::PlusMP_Skills |
| 重型装甲 | `B_S2_Tank_P` | 仅本机 | 保留原版事件 DamageTake |
| 支配 | `B_S3_Boss_Pope_P_0` | 仅本机 | 保留原版事件 BattleStart、FixedUpdate、Turn、TurnEnd |
| 精神支配 | `B_S3_Pope_0_T` | 仅本机 | 保留原版事件 Awake、Del、Resist |
| 恐怖思维 | `B_S3_Pope_1_T` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 精神衰弱 | `B_S3_Pope_2_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 弥漫性支配 | `B_S3_Pope_3_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 绝对服从 | `B_S3_Pope_P_2` | 仅本机 | 保留原版事件 Attack、AttackEffect、FixedUpdate、Hit、KillEffect、SelfdestroyPlus、Turn、TurnEnd |
| 幽灵 | `B_S3_Wolf_0` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Dodge、Hit） |
| 监视者 | `B_S4_4thDochi_0` | 仅本机 | 保留原版事件 AttackEffect、DrawInput |
| 电击 | `B_S4_Guard_0_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 灼伤 | `B_S4_Guard_1_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 王的权能 | `B_S4_King_Last` | 仅本机 | 保留原版事件 FixedUpdate、Turn |
| 索命之链 | `B_S4_King_minion_0_0_T` | 仅本机 | 保留原版事件 Awake、FixedUpdate、TurnEnd |
| 庇佑之柱 | `B_S4_King_minion_1_P` | 仅本机 | 保留原版事件 DamageTake、Dead |
| 攻击力增加！ | `B_S4_King_P_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 所受恢复量减少 | `B_S4_King_P1_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_S4_King_P1_2_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 无敌 | `B_S4_King_P1_Half` | 仅本机 | 保留原版事件 SkillUse |
| 流血 | `B_S4_King_P2_1_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 束缚 | `B_S4_King_P2_Last` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 王的权利 | `B_S4_King_P2_P` | 仅本机 | 保留原版事件 Del、DrawInput、FixedUpdate、TurnEnd、Turns |
| 净化雷电虚弱 | `B_S4_King_P2Start_1_T` | 仅本机 | 脚本持有实例状态 BuffPer |
| 王的意志 | `B_S4_King_P2Start_S` | 仅本机 | 保留原版事件 FixedUpdate、Turn、TurnEnd |
| 流血 | `B_S4_Lancer_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 流血 | `B_Samurai_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 戒备 | `B_Samurai_1_S` | 仅本机 | 保留原版事件 Counter、Dodge、Hit、Wait |
| 流血 | `B_Samurai_1_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 鳞甲保护 | `B_ScalesArmor` | 仅本机 | 依赖原版脚本成员 Buff::BarrierHP |
| 活力卷轴 | `B_Scroll_Vitality` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 痛苦抵抗减少 | `B_ShadowPriest_0_T_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 痛苦抵抗增加 | `B_ShadowPriest_0_T_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 蚕食 | `B_ShadowPriest_1_T` | 玩家施加共享 | 房主执行死亡回调并广播每层的落点和剩余时间 |
| 暗黑庇佑 | `B_ShadowPriest_11_T` | 玩家施加共享 | 房主执行死亡回调并广播每层的落点和剩余时间 |
| 暗黑圣堂 | `B_ShadowPriest_13_T` | 仅本机 | 保留原版事件 DamageTake、DealDamage、get_MainThurible |
| 暗黑屏障 | `B_ShadowPriest_3_T` | 仅本机 | 护盾有独立的剩余吸收量 |
| 献祭标记 | `B_ShadowPriest_4_T` | 玩家施加共享 | 两次受击机会由房主统一消耗，成功施加的蚕食同步到各端 |
| （未命名） | `B_ShadowPriest_7_S` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 灵魂印记 | `B_ShadowPriest_7_T` | 玩家施加共享 | 各队体力变化触发印记，按施加时的攻击力计算。房主累计实际伤害，到达门槛后引爆一次并解除 |
| 灵魂吸收 | `B_ShadowPriest_8_T` | 仅本机 | 移除时改变个人灵魂香炉充能 |
| （未命名） | `B_ShadowPriest_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 灵魂收割 | `B_ShadowPriest_P_0` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 坚硬的皮肤 | `B_ShieldPotion` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 灼伤 | `B_Shiranui_2_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 火花之舞 | `B_Shiranui_3_T` | 仅本机 | 保留原版事件 Damage、FixedUpdate、SKillUseHand_Team |
| 火舞·火墙 | `B_Shiranui_Bonus_1` | 仅本机 | 保留原版事件 DamageTake |
| 火舞·灰烬 | `B_Shiranui_Bonus_2` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 火舞绘本 | `B_Shiranui_DLC_Relic` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 保护罩 | `B_Shiranui_DLCEquip` | 仅本机 | 依赖原版脚本成员 Buff::BChar |
| 旧佛珠 | `B_Shiranui_DLCEquip_0` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 无法使用旧佛珠 | `B_Shiranui_DLCEquip_1` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 受到暴击的概率增加 | `B_Shotgun_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 标记强化 | `B_SilverStein_11_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 灼伤 | `B_SilverStein_12_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 靶子 | `B_SilverStein_13_T` | 玩家施加共享 | 按施加者攻击计算加成，目标死亡后由最后成功施加当前标记的玩家抽回对应技能 |
| 猎熊陷阱 | `B_SilverStein_2_T` | 仅本机 | 保留原版事件 FixedUpdate、Targeted |
| 掉入陷阱！ | `B_SilverStein_2_T_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 闪避率增加！ | `B_SilverStein_3_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 短兵相接 | `B_SilverStein_3_T_0` | 玩家施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 超载 | `B_SilverStein_4_S` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 冰冻！ | `B_SilverStein_6_T` | 玩家施加共享 | 冰冻与原版净化作用于本机敌人，特殊移除按层传递 |
| 速射 | `B_SilverStein_7_S` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 重装弹药 | `B_SilverStein_P_0` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_SilverStein_P_0 |
| 西尔弗斯坦的标记 | `B_SilverStein_P_1` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `B_SilverStein_P_2` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 协同攻击 | `B_Sizz_0_T` | 仅本机 | 保留原版事件 SkillUse |
| 伊芙攻击力增加 | `B_Sizz_1_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 伊芙（提线木偶） | `B_Sizz_10_T` | 仅本机 | 依赖专用基类 P_Sizz_0 |
| 保护罩 | `B_Sizz_11_T` | 仅本机 | 护盾有独立的剩余吸收量 |
| 伊芙的保护 | `B_Sizz_2_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 重生 | `B_Sizz_3_T` | 仅本机 | 保留原版事件 TurnEnd |
| 牺牲伊芙 | `B_Sizz_4_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_Sizz_5_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 反击！ | `B_Sizz_6_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 所受治疗量增加 | `B_Sizz_6_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 干扰攻击 | `B_Sizz_7_T` | 仅本机 | 保留原版事件 SkillUsePlayer_Buff |
| 防晒霜 | `B_SizzDLCEquip` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| （未命名） | `B_SkillEn_Azar_1` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 倒计时技能法力值减少 | `B_SkillEn_Lian_0` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 防御力减少 | `B_SkillEn_Queen_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 狙击手 | `B_Sniper_0` | 仅本机 | 保留原版事件 Del、FixedUpdate、Turn1 |
| （未命名） | `B_SnowGiant_0_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 重生 | `B_SnowGiant_1_0_T` | 仅本机 | 依赖原版脚本成员 Buff::BChar |
| （未命名） | `B_SnowGiant_1_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 干扰抵抗、暴击减少 | `B_SnowGiant_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 闪避率减少 | `B_SnowGiant_2_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 角斗士的靶子 | `B_SR_GunManBoss_P` | 仅本机 | 保留原版事件 BattleStart、BattleStartUIOnBefore、Dead、Draw、FixedUpdate、Start1、StartSilver |
| 靶子 | `B_SR_GunManBoss_P_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 对手 | `B_SR_GunmanBoss_P_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 闪光弹 | `B_SR_GunManBoss_P2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 快速拔枪 | `B_SR_GunManBoss_P3` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 邪恶光环 | `B_Statue1_T_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 闪避率减少 | `B_Statue1_T_1` | 玩家或敌人施加共享 | 在敌方目标运行原版效果，特殊驱散按施加层同步 |
| 星之手 | `B_StellarHand` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| （未命名） | `B_Story_WitchBoss_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_Story_WitchBoss_Summon` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 同花顺 | `B_StraightFlush` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 坚韧 | `B_Strangth` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| （未命名） | `B_Sunset_E` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 泳装 | `B_Swimsuit_SwimDLC` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 星之剑增益 | `B_SwordOfStar` | 仅本机 | 保留原版事件 Buffadded |
| 一杯热茶 | `B_Table_S_0` | 仅本机 | 保留原版事件 Awake、Hit |
| 礼仪教育 | `B_Table_S_1` | 仅本机 | 保留原版事件 Awake、Hit |
| 发怒！ | `B_Taunt` | 仅本机 | 保留原版事件 <SkillUse>b__4_0、Awake、FixedUpdate、SkillUse、SkillUseAfter |
| 龙舌兰 | `B_Tequila` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 诈唬 | `B_TheDealer_0` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 洞察 | `B_TheDealer_1` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Dodge、Hit） |
| 积分 | `B_TheDealer_2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 筹码的重量 | `B_TheDealer_3` | 仅本机 | 当前程序集无法解析数据指定的脚本 B_TheDealer_3 |
| 防御力弱化 | `B_TheLight_1_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 燃烧的火焰 | `B_TheLight_2_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 燃烧的盾牌 | `B_TheLight_3_S` | 仅本机 | 保留原版事件 DamageTake |
| 燃烧的十字架 | `B_TheLight_Cross_S` | 仅本机 | 保留原版事件 DamageTake |
| （未命名） | `B_TheUltimateCard` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 荆棘藤蔓 | `B_ThornStem` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（DamageTake） |
| B_Torch_Bonus | `B_Torch_Bonus_T` | 仅本机 | 保留原版事件 SKillUseHand_Team |
| 神圣火把 | `B_TorchEffect` | 仅本机 | 保留原版事件 CodeUpdate、FixedUpdate、HealDone、HealSpred、Healed |
| 黑雾防护 | `B_TorchShield` | 仅本机 | 保留原版事件 FogDamageChange |
| 癫狂之痕 | `B_Trailofmadness_Ally` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `B_Trailofmadness_E` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| TrialofBrave | `B_TrialofBrave` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 流血 | `B_TrialofBrave_2_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 弱化 | `B_TrialofBrave_4_T` | 玩家施加共享 | 本机处理实际命中或治疗事件，按实际触发同步消层与驱散（Hit） |
| （未命名） | `B_TrialofBrave_stageplus` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 力量试炼 | `B_TrialofStrength` | 仅本机 | 保留原版事件 DamageTake、FixedUpdate |
| 力量试炼 | `B_TrialofStrength_Ally` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 防御力增加 | `B_TrialofStrength_TauntEnemy` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 所受暴击率增加 | `B_Trisha_0_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 流血 | `B_Trisha_3_0_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 暴露弱点 | `B_Trisha_3_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 暴露弱点 | `B_Trisha_3_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 特丽莎的绷带 | `B_Trisha_4_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 暴击率增加 | `B_Trisha_5_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 暗影步 | `B_Trisha_6` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 暗影步 | `B_Trisha_6_S` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| （未命名） | `B_Trisha_6_T` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 刺穿的心脏 | `B_Trisha_7` | 玩家施加共享 | 施加减益的一端触发刺穿，远端施加者攻击取自对应层 |
| 影刺 | `B_Trisha_8_S` | 仅本机 | 保留原版事件 FixedUpdate |
| 影子分身 | `B_Trisha_P_0` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 凝神 | `B_Trisha_P_1` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 致命 | `B_Trisha_P_2` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 增加1点费用 | `B_Tumbledochi_T` | 仅本机 | 依赖原版脚本成员 PlusMP::PlusMP_Skills |
| （未命名） | `B_TutorialSandbag_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `B_TutorialSandbag2_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 月光帷幕 | `B_TW_Blue_2_T` | 仅本机 | 每次本机敌人获得减益，本机已有的帷幕按原版增加护盾。共享减益在接收端也触发，确认自己施加的减益不会重复触发。 |
| 治疗力增加 | `B_TW_Blue_9_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 月海 | `B_TW_Blue_R2_S` | 仅本机 | 保留原版事件 BuffRemove |
| 日炎 | `B_TW_Red_3_T` | 玩家施加共享 | 友军获得增益时，由获得增益的一端按原版结算伤害；月光帷幕使用原版特殊倍率。 |
| 太阳耀斑 | `B_TW_Red_R2_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 黑魔法师的骷髅 | `B_WarlockSkull` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 水管 | `B_WaterHose_SwimDLC` | 仅本机 | 保留原版事件 Buffadded、DamageTakeChange_sumoperation、get_Per |
| 西瓜 | `B_WaterMelon_SwimDLC` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 戏水游泳圈 | `B_WaterplayTube` | 仅本机 | 保留原版事件 CanSkillBuffAdd |
| 磨刀石 | `B_Whetstone` | 仅本机 | 保留原版事件 FixedUpdate、SKillUseHand_Team |
| 被操纵的人偶 | `B_Witch_0_S_T` | 仅本机 | 依赖原版脚本成员 SaveManager::get_NowData |
| 狂暴 | `B_Witch_1_S_T` | 仅本机 | 依赖原版脚本成员 SaveManager::get_NowData |
| 弱化诅咒 | `B_Witch_2_T` | 仅本机 | 依赖原版脚本成员 SaveManager::get_NowData |
| 残暴的痛苦 | `B_Witch_P_0_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 诅咒 | `B_WitchBoss_P` | 仅本机 | 保留原版事件 Hit、TextOut、Turn |
| 魔女的诅咒 | `B_WitchRelic` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 残暴的痛苦 | `B_WitchRelic_T` | 玩家施加共享 | 房主按层结算持续伤害或治疗 |
| 所有抵抗力减少 | `B_Wolf_0_T` | 仅本机 | 可跨战斗保存的队伍或角色状态 |
| 保护体力极限 | `Lian_2_S` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 不稳定的机械 | `P_Animatronics` | 仅本机 | 保留原版事件 DamageTake |
| 炸弹小丑 | `P_BombClown_0` | 仅本机 | 保留原版事件 AttackEffect、BombAdd、BombStart、BossLose、FixedUpdate、PhaseBombAdd、PhaseBombAdd2、Turn1、s_BombAdd |
| （未命名） | `P_Dorchi` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `P_DorchiX` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 森林之剑 | `P_DorchiX_Sword` | 仅本机 | 保留原版事件 DeadAfter、FixedUpdate |
| （未命名） | `P_DorchiX_SwordUser` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| P_FanaticBoss | `P_FanaticBoss` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 异端审判官的盾牌 | `P_FanaticBoss_Summon` | 仅本机 | 保留原版事件 Dead |
| 共享体力值 | `P_Guard_LifeShare` | 仅本机 | 保留原版事件 DeadAfter、HPChange、Turn |
| （未命名） | `P_Gunman` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `P_LBossFirst_OnlyDefeat` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 治愈光圈 | `P_Leryn_0` | 仅本机 | 护盾有独立的剩余吸收量 |
| （未命名） | `P_ProgramMaster` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 无形之形 | `P_ProgramMaster_0_P` | 仅本机 | 保留原版事件 Buffadded、DamageTakeChange_sumoperation |
| 躯干 | `P_ProgramMaster_LucyAttack` | 仅本机 | 保留原版事件 AttackEnd、Attacked、DamageTake、DamageTakeChange、FixedUpdate、HPChange、LastAttack、Turn |
| 躯干 | `P_ProgramMaster_LucyAttack2` | 仅本机 | 保留原版事件 AttackEnd、Attacked、DamageTake、FixedUpdate、HPChange、Turn |
| 找回力量 | `P_ProgramMaster_P2` | 仅本机 | 保留原版事件 TurnEnd |
| 程序管理员 | `P_ProgramMaster_Shield` | 仅本机 | 保留原版事件 DamageTakeChange、TurnEnd |
| 管理员权限 | `P_ProgramMaster2_0` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 负隅顽抗 | `P_ProgramMaster2_LucyAttack` | 仅本机 | 当前程序集无法解析数据指定的脚本 P_ProgramMaster2_LucyAttack |
| （未命名） | `P_ProgramMaster2_P` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 无法干扰 | `P_Queen_0` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `P_Queen_B` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 设定目标 | `P_S4_Golem_0` | 仅本机 | 保留原版事件 FixedUpdate |
| 设定目标 | `P_S4_Golem2_0` | 仅本机 | 保留原版事件 FixedUpdate |
| （未命名） | `P_S4_Guard` | 仅本机 | 保留原版事件 AttackTwice、Hit、Turn |
| （未命名） | `P_S4_King` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 火刺猬 | `P_S4_MagicDochi` | 仅本机 | 保留原版事件 SkillUsePlayer_Buff |
| （未命名） | `P_S4_SleepDochi_0` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `P_Shiranui` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 人偶伊芙 | `P_Sizz_0` | 仅本机 | 保留原版事件 AttackEffect、AttackStack、Dodge、EveAttack、EveAttackFree、FixedUpdate、Hit、MissEffect、get_AttackC、get_Stack、set_Stack |
| 赌徒 | `P_TheDealer` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 能量碎片 | `P_TrialofBrave_Enemy_summon` | 仅本机 | 保留原版事件 AfterDeadSummon、Dead、Del、Del1 |
| （未命名） | `P_TrialofBrave_Enemy_summon_stageplus` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| （未命名） | `Scroll_Quick_Buff` | 仅本机 | 原版隐藏状态；只在本机保留其脚本生命周期 |
| 神圣印记 | `TheLight_P_0` | 仅本机 | 保留原版事件 Dead、FixedUpdate、Turn1 |
| 神圣残骸 | `TheLight_P_0_1` | 玩家施加共享 | 数据或纯属性效果；各端独立计时 |
| 神圣卡洛尔 | `TheLight_P_1` | 仅本机 | 保留原版事件 BattleStart、DEAD、FixedUpdate、Start、Start1、Turn、TurnEnd |
