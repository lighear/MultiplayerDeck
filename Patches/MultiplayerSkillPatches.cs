using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GameDataEditor;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using ChronoArkMod;

namespace MultiplayerDeck
{
    [HarmonyPatch]
    internal static class InitialLucySkill
    {
        private static bool Replace => MultiplayerDeck_Plugin.IsMultiplayer && MultiplayerDeck_Plugin.Setting("ReplaceInitialLucy");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(CharSelectMainUIV2), "Co_Apply"));
            yield return AccessTools.Method(typeof(CharSelectMainUIV2), "SpecialApply");
        }

        private static GameObject OpenPicker(string path, AddressableLoadManager.ManageType type) =>
            Replace ? null : UIManager.InstantiateActiveAddressable(path, type);

        private static string StartingKey(NewSaveData save) => Replace ? MultiplayerSkills.Teamwork : save._lucyBasicSkillKey;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var open = AccessTools.Method(typeof(UIManager), "InstantiateActiveAddressable", new[] { typeof(string), typeof(AddressableLoadManager.ManageType) });
            var selected = AccessTools.Field(typeof(NewSaveData), "_lucyBasicSkillKey");
            foreach (var code in instructions)
            {
                if (code.Calls(open)) code.operand = AccessTools.Method(typeof(InitialLucySkill), nameof(OpenPicker));
                if (code.LoadsField(selected))
                {
                    code.opcode = OpCodes.Call;
                    code.operand = AccessTools.Method(typeof(InitialLucySkill), nameof(StartingKey));
                }
                yield return code;
            }
        }
    }

    internal static class TeamworkFountain
    {
        private static bool HasTeamwork() => MultiplayerDeck_Plugin.IsMultiplayer &&
            PlayData.TSavedata.LucySkills.Contains(MultiplayerSkills.Teamwork);

        [HarmonyPatch(typeof(RE_FountainOblivion), "ButtonTextChange")]
        private static class OptionText
        {
            private static void Prefix(ref string ButtonText)
            {
                if (HasTeamwork()) ButtonText = ButtonText.Replace("&a", new GDESkillData(MultiplayerSkills.Teamwork).Name);
            }
        }

        [HarmonyPatch(typeof(RE_FountainOblivion), "RemoveLucySkill")]
        private static class RemoveStarter
        {
            private static bool Prefix() => !HasTeamwork() || !PlayData.TSavedata.LucySkills.Remove(MultiplayerSkills.Teamwork);
        }

        // 泉水先移除初始技能，再展示升级牌。进入事件时记下本次升级的对象。
        [HarmonyPatch(typeof(RE_FountainOblivion), "MainEvent")]
        private static class Upgrade
        {
            private static string UpgradeKey(bool teamwork) => teamwork ? MultiplayerSkills.TeamworkPlus : GDEItemKeys.Skill_S_Lucy_0_Plus;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
            {
                var teamwork = generator.DeclareLocal(typeof(bool));
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TeamworkFountain), nameof(HasTeamwork)));
                yield return new CodeInstruction(OpCodes.Stloc, teamwork);
                foreach (var code in instructions)
                {
                    if (code.LoadsField(AccessTools.Field(typeof(GDEItemKeys), nameof(GDEItemKeys.Skill_S_Lucy_0_Plus))))
                    {
                        code.opcode = OpCodes.Ldloc;
                        code.operand = teamwork;
                        yield return code;
                        yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Upgrade), nameof(UpgradeKey)));
                    }
                    else yield return code;
                }
            }
        }
    }

    [HarmonyPatch(typeof(SKillCollection), "IsShowLucySkill")]
    internal static class LucyCollection
    {
        private static void Postfix(string key, ref bool __result)
        {
            if (key == MultiplayerSkills.Teamwork || key == MultiplayerSkills.TeamworkPlus) __result = true;
        }
    }

    [HarmonyPatch(typeof(SKillCollection), "SkillAdd")]
    internal static class MultiplayerSkillCollection
    {
        private static Sprite teamIcon;

        private static void AddTeamIcon(SkillPrefab view)
        {
            var anchor = (RectTransform)view.LucyFace.transform;
            if (teamIcon == null)
            {
                string path = ModManager.getModInfo("MultiplayerDeck").assetInfo.ImageFromFile("MultiplayerSkill.png");
                teamIcon = AddressableLoadManager.LoadAsyncCompletion<Sprite>(path, AddressableLoadManager.ManageType.Collection);
            }
            var icon = new GameObject("MultiplayerSkillIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = icon.rectTransform;
            rect.SetParent(anchor.parent, false);
            rect.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
            rect.anchorMin = anchor.anchorMin;
            rect.anchorMax = anchor.anchorMax;
            rect.pivot = anchor.pivot;
            rect.sizeDelta = anchor.sizeDelta;
            rect.anchoredPosition = anchor.anchoredPosition;
            rect.localScale = Vector3.Scale(anchor.localScale, new Vector3(0.88f, 1f, 1f));
            icon.sprite = teamIcon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var outline = icon.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color32(27, 44, 47, 235);
            outline.effectDistance = new Vector2(1f, -1f);
        }

        private static void Postfix(SKillCollection __instance, string Key, List<GameObject> ___MySkills)
        {
            var keys = Key == "Lucys" ? new[] { MultiplayerSkills.Teamwork, MultiplayerSkills.TeamworkPlus } :
                MultiplayerSkills.ByCharacter.TryGetValue(Key, out var characterKeys) ? characterKeys : null;
            if (keys == null) return;
            foreach (var view in ___MySkills.Select(item => item.GetComponent<SkillPrefab>()))
            {
                int index = System.Array.IndexOf(keys, view.Data?.Key);
                if (view.CharKey != Key || index < 0) continue;
                view.ClassNum = Key == "Lucys" ? -2 + index : 4 + index;
                if (Key != "Lucys" && view.LucyFace.transform.parent.Find("MultiplayerSkillIcon") == null)
                    AddTeamIcon(view);
                if (!view.IsUnknown) continue;
                view.IsUnknown = false;
                view.SkillImage.GetComponent<_2dxFX_GrayScale>()._EffectAmount = 0f;
                view.SkillName.text = view.Data.Name;
                view.SkillTargetText.text = __instance.SkillTarget(view.Data.Target);
                view.Crystal.gameObject.SetActive(true);
                view.MPNum.gameObject.SetActive(true);
                view.Effect.SetActive(true);
            }
        }
    }
}
