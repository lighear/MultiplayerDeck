using System;
using System.Collections.Generic;
using System.Linq;
using GameDataEditor;
using MultiplayerDeck.Network.Messages;

namespace MultiplayerDeck
{
    // The receiving team owns both the previews and their legality. Keep the shuffled
    // order for the whole selection so polling cannot reroll the named caster.
    internal sealed class AllyCastOffer
    {
        internal readonly string Selection;
        private readonly List<Skill> candidates = new List<Skill>();
        private readonly Dictionary<int, (Skill skill, BattleChar target, string ticket)> shown = new Dictionary<int, (Skill, BattleChar, string)>();
        private readonly BattleTeam team = BattleSystem.instance.AllyTeam;

        internal AllyCastOffer(AllyCastMessage inquiry)
        {
            Selection = inquiry.Selection;
            if (inquiry.Step == AllyCastStep.InspectItem)
            {
                var itemSkill = AllyCastItem.Rebuild(inquiry, team);
                if (itemSkill != null) candidates.Add(itemSkill);
                return;
            }
            var dto = inquiry.Card;
            foreach (var actor in Casters(dto.MasterKey))
            {
                var skill = SkillSerializer.RebuildFor(dto, actor);
                skill.BasicSkill = inquiry.Basic;
                skill.FreeUse = inquiry.Free;
                if (inquiry.PopeControlled)
                    skill.ExtendedAdd(new RemotePopeAttack());
                candidates.Add(skill);
            }
        }

        private IEnumerable<BattleChar> Casters(string original)
        {
            // Battle Lucy has a team and a skill owner, but no investigator data or role.
            if (original == "Lucy")
            {
                if (team.LucyAlly?.Info != null) yield return team.LucyAlly;
                yield break;
            }
            var role = new GDECharacterData(original).Role?.Key;
            foreach (var actor in team.Chars.Where(a => a?.Info != null)
                .OrderBy(a => a.Info.KeyData == original ? 0 : role != null && a.Info.GetData?.Role?.Key == role ? 1 : 2)
                .ThenBy(a => Guid.NewGuid()))
                yield return actor;
        }

        internal static bool Supports(Skill skill)
        {
            if (skill?.MySkill == null) return false;
            var card = BattleSyncManager.GetSkillKey(skill);
            if (card == MultiplayerSkills.Teamwork || card == MultiplayerSkills.TeamworkPlus) return false;
            var key = skill.TargetTypeKey;
            return key == GDEItemKeys.s_targettype_ally || key == GDEItemKeys.s_targettype_otherally ||
                key == GDEItemKeys.s_targettype_all_ally || key == GDEItemKeys.s_targettype_all ||
                key == GDEItemKeys.s_targettype_all_onetarget || key == GDEItemKeys.s_targettype_deathally;
        }

        private bool Legal(Skill skill, BattleChar target) => skill.Master != null && !skill.Master.IsDead &&
            !skill.Master.GetStat.Vanish && (skill.Master == team.DummyChar || skill.Master == team.LucyAlly || team.Chars.Contains(skill.Master)) &&
            (!skill.Master.GetStat.Stun || skill.CanUseStun) && !skill.NotAvailable &&
            skill.AllExtendeds.All(e => e.Terms() && e.ButtonSelectTerms()) &&
            Supports(skill) && BattleSystem.IsSelect(target, skill);

        private int CasterSlot(Skill skill) => skill.Master == team.DummyChar ? -3 : skill.Master == team.LucyAlly ? -2 : team.Chars.IndexOf(skill.Master);

        internal AllyCastTarget[] Describe()
        {
            var rows = new List<AllyCastTarget>();
            for (int i = 0; i < team.Chars.Count; i++)
            {
                var target = team.Chars[i];
                if (target?.Info == null) continue;
                var skill = candidates.FirstOrDefault(s => Legal(s, target));
                if (!shown.TryGetValue(i, out var row) || row.target != target || row.skill != skill)
                    shown[i] = row = (skill, target, Guid.NewGuid().ToString("N"));
                rows.Add(new AllyCastTarget { Slot = i, Key = target.Info.KeyData, Name = target.Info.Name,
                    HP = target.HP, MaxHP = target.GetStat.maxhp, Recovery = target.Recovery,
                    Ticket = row.ticket, CasterSlot = skill == null ? -1 : CasterSlot(skill) });
            }
            return rows.ToArray();
        }

        internal bool Resolve(AllyCastMessage click, out Skill skill, out BattleChar target)
        {
            skill = null; target = null;
            if (!shown.TryGetValue(click.Slot, out var row) || row.skill == null || click.Ticket != row.ticket || click.Slot >= team.Chars.Count ||
                row.target != team.Chars[click.Slot] || CasterSlot(row.skill) != click.CasterSlot || !Legal(row.skill, row.target)) return false;
            // Some cards veto a click (for example, targeting Phoenix at death's door).
            // Run the click hooks once on actual selection, never while hovering or polling.
            var battle = BattleSystem.instance;
            var previous = battle.SelectedSkill;
            var actor = battle.ActionAlly;
            try
            {
                battle.SelectedSkill = row.skill;
                battle.ActionAlly = row.skill.Master as BattleAlly;
                if (row.skill.AllExtendeds.Any(e => !e.Special_TargetSelectClick(row.target))) return false;
                skill = row.skill; target = row.target;
                return true;
            }
            finally { battle.SelectedSkill = previous; battle.ActionAlly = actor; }
        }
    }
}
