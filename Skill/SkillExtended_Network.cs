using ChronoArkMod;
using MultiplayerDeck.Network.Messages;
using System;
using System.Collections.Generic;
using System.Linq;
using Debug = UnityEngine.Debug;

namespace MultiplayerDeck
{
    public class SkillExtended_Network : Skill_Extended
    {
        private List<int> values = new List<int>();
        protected IReadOnlyList<int> CustomNumbers => values;

        public void AddCustomNumbers(bool reset, params int[] numbers)
        {
            values = reset ? new List<int>() : new List<int>(values);
            values.AddRange(numbers);
        }

        protected virtual void LocalSkillEffect(List<BattleChar> targets) { }
        protected virtual void RemoteSkillEffect(List<BattleChar> targets) { }
        protected virtual void SharedSkillEffect(List<BattleChar> targets) { }

        public override void SkillUseSingle(Skill SkillD, List<BattleChar> Targets)
        {
            base.SkillUseSingle(SkillD, Targets);
            LocalSkillEffect(Targets);
            SharedSkillEffect(Targets);
            SendSkillEffect(SkillD, Targets);
        }

        protected void SendSkillEffect(Skill SkillD, List<BattleChar> Targets)
        {
            var message = NetworkSkillEffectMessage.Capture(this, Targets);
            if (message == null) return;
            message.CustomNumbers.AddRange(values);
            MessageDispatcher.Send(message);
        }

        /// <summary>
        /// 应用远程技能效果（从已反序列化的数据）。
        /// </summary>
        public static bool ApplySkillEffect(string skillKey, List<(bool isEnemy, string key, int position)> targetInfos, List<int> customNumbers)
        {
            if (string.IsNullOrEmpty(skillKey)) return false;
            // 消息携带完整类名，原版只会在游戏程序集内解析不带程序集名的类型。
            Type type = typeof(SkillExtended_Network).Assembly.GetType(skillKey) ?? ModManager.GetType(skillKey);
            if (type == null)
            {
                type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(skillKey))
                    .FirstOrDefault(candidate => candidate != null && typeof(SkillExtended_Network).IsAssignableFrom(candidate))
                    ?? ModManager.GetType(skillKey.Split('.').Last());
            }
            if (type == null || type.IsAbstract || !typeof(SkillExtended_Network).IsAssignableFrom(type))
            {
                Debug.LogError("[NetworkSkill] Unknown network skill: " + skillKey);
                return false;
            }

            SkillExtended_Network extended = (SkillExtended_Network)Activator.CreateInstance(type);

            List<BattleChar> targets = new List<BattleChar>();
            if (targetInfos != null)
            {
                foreach (var info in targetInfos)
                {
                    BattleChar target = TargetHelper.FindCertainTarget(info.isEnemy, info.key, info.position);
                    if (target != null)
                        targets.Add(target);
                }
            }

            if (customNumbers != null)
                extended.values.AddRange(customNumbers);

            extended.RemoteSkillEffect(targets);
            extended.SharedSkillEffect(targets);
            return true;
        }
    }
}
