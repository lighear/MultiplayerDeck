using MultiplayerDeck.Network;
using ChronoArkMod;
using GameDataEditor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    internal sealed class TeammateCastRow : MonoBehaviour
    {
        private CanvasGroup fade;
        private float started;

        internal static void Show(BattleActWindow window, RemotePlayer sender, string skill, string key)
        {
            if (window?.CastingGroup == null || window.Window?.SkillButton == null) return;
            var template = window.Window.SkillButton.GetComponentInChildren<SkillButton>(true);
            if (template == null) return;
            var parent = window.CastingGroup.transform;
            var rows = parent.GetComponentsInChildren<TeammateCastRow>();
            if (rows.Length >= 3)
            {
                rows[0].gameObject.SetActive(false);
                Destroy(rows[0].gameObject);
            }
            var root = Instantiate(window.Window.SkillButton, parent, false);
            root.name = "Teammate cast";
            var card = root.GetComponentInChildren<SkillButton>();
            var shell = root.GetComponent<SkillButtonMain>();
            // Retain the prefab geometry, masks, border and crystal. Deactivate native input and game logic.
            foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (!(script is Graphic || script is Mask || script is RectMask2D || script is LayoutElement))
                    script.enabled = false;
            foreach (var animator in root.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
            foreach (var group in root.GetComponentsInChildren<CanvasGroup>(true)) group.ignoreParentGroups = false;
            if (shell.SkillbuttonBig != null) shell.SkillbuttonBig.gameObject.SetActive(false);
            if (shell.SkillNum != null) shell.SkillNum.gameObject.SetActive(false);
            card.WasteButton.SetActive(false);
            card.Counting.gameObject.SetActive(false);
            card.SEImage.gameObject.SetActive(false);
            card.FaceObj.SetActive(false);
            card.Face_Small.gameObject.SetActive(true);
            card.CastingArrowObj.SetActive(false);
            if (sender?.pixmap != null)
            {
                var face = new GameObject("Player avatar", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                face.rectTransform.SetParent(card.Face_Small.transform, false);
                float side = card.Face_Small.rectTransform.rect.height;
                face.rectTransform.sizeDelta = new Vector2(side, side);
                face.texture = sender.pixmap;
                face.raycastTarget = false;
                card.Face_Small.enabled = false;
            }
            else
            {
                var path = ModManager.getModInfo("MultiplayerDeck").assetInfo.ImageFromFile("MultiplayerSkill.png");
                AddressableLoadManager.LoadAsyncAction(path, AddressableLoadManager.ManageType.Battle, card.Face_Small);
                card.Face_Small.preserveAspect = true;
            }

            var data = string.IsNullOrEmpty(key) ? null : new GDESkillData(key);
            if (!string.IsNullOrEmpty(data?.Image_1_Path))
                AddressableLoadManager.LoadAsyncAction(data.Image_1_Path, AddressableLoadManager.ManageType.Battle, card.SkillImage);
            card.Name.richText = false;
            card.Name.enableWordWrapping = false;
            card.Name.overflowMode = TextOverflowModes.Ellipsis;
            card.Name.text = skill;
            var caption = Instantiate(card.Name, card.Name.transform.parent, false);
            caption.fontSize = 15;
            caption.color = new Color(.66f, .93f, .92f);
            caption.rectTransform.anchoredPosition += Vector2.up * 13;
            caption.text = sender?.userName;
            card.Name.rectTransform.anchoredPosition -= Vector2.up * 7;
            card.MpIconObject.SetActive(true);
            card.MP.gameObject.SetActive(true);
            card.MPIcon.sprite = card.OriginMP;
            card.MP.text = data?.UseAp.ToString() ?? "–";

            // Native casting navigation discovers SkillButton components even when disabled.
            foreach (var button in root.GetComponentsInChildren<SkillButton>(true)) DestroyImmediate(button);
            DestroyImmediate(shell);
            var row = root.AddComponent<TeammateCastRow>();
            row.fade = root.GetComponent<CanvasGroup>() ?? root.AddComponent<CanvasGroup>();
            row.fade.blocksRaycasts = row.fade.interactable = false;
            row.started = Time.unscaledTime;
        }

        private void Update()
        {
            float age = Time.unscaledTime - started;
            fade.alpha = Mathf.Clamp01(Mathf.Min(age / .12f, (4f - age) / .35f));
            if (age >= 4f) Destroy(gameObject);
        }
    }
}
