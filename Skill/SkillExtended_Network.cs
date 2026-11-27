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

        public virtual void LocalSkillEffect(List<BattleChar> Targets)
        {
        }

        public virtual void RemoteSkillEffect(List<BattleChar> Targets)
        {

        }

        public override void SkillUseSingle(Skill SkillD, List<BattleChar> Targets)
        {
            base.SkillUseSingle(SkillD, Targets);
            var message = SharedSkillMessage.Capture(this, SkillD, Targets);
            LocalSkillEffect(Targets);
            SharedSkillEffect(SkillD, Targets);
            Broadcast(message);
        }

        protected void SendSkillEffect(Skill SkillD, List<BattleChar> Targets)
        {
            Broadcast(SharedSkillMessage.Capture(this, SkillD, Targets));
        }

        private void Broadcast(SharedSkillMessage message)
        {
            if (message == null) return;
            message.Numbers.AddRange(values);
            MessageDispatcher.Send(message);
        }

        protected virtual void SharedSkillEffect(Skill skill, List<BattleChar> targets) { }

        internal void ApplyReceived(Skill skill, List<BattleChar> targets, List<int> numbers)
        {
            values = numbers;
            RemoteSkillEffect(targets);
            SharedSkillEffect(skill, targets);
        }

        /// <summary>
        /// 应用远程技能效果（从已反序列化的数据）。
        /// </summary>
        public static bool ApplySkillEffect(string skillKey, List<(bool isEnemy, string key, int position)> targetInfos, List<int> customNumbers)
        {
            Type type = ModManager.GetType(skillKey);
            if (type == null)
            {
                type = ModManager.GetType(skillKey.Split('.').Last());
            }
            if (type == null || !typeof(SkillExtended_Network).IsAssignableFrom(type))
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
            return true;
        }
    }
}
