using System.Collections.Generic;
using System.Linq;
using I2.Loc;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MultiplayerDeck
{
    // Drive the original casino prefab from the host's timeline on both the spinner and spectators.
    internal sealed class RelayWheelView : MonoBehaviour
    {
        private static RelayWheelView current;
        private UI_MiniGame_Roulette wheel;
        private NetworkEventTile tile;
        private int round;
        private RelayWheelFace face;
        private RectTransform pointer;
        private float localSpinStart, shownTime, closeTime, pressedAt;
        private int displayedTick, requestedTick = -1;
        private bool spinner, fastMotion, closing;
        private GameObject spectatorCanvas;
        private TextMeshProUGUI title;
        private string heading, levelLabel, resultLabel;

        internal static void Show(RelayRouletteState state)
        {
            if (current != null && current.tile == NetworkEventSession.Tile && current.round == state.Round) return;
            if (current != null) Destroy(current.gameObject);
            GameObject overlay = null;
            Transform parent = UIManager.inst.ActiveSlot.transform;
            if (state.Spinner != NetworkEventSession.Self)
            {
                // ActiveSlot marks its children as modal even if their raycasts are disabled.
                overlay = new GameObject("Relay spectator", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                var canvas = overlay.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 500;
                var scaler = overlay.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                var corner = new GameObject("Wheel inset", typeof(RectTransform)).GetComponent<RectTransform>();
                corner.SetParent(overlay.transform, false);
                corner.anchorMin = corner.anchorMax = Vector2.right;
                corner.pivot = Vector2.right;
                corner.sizeDelta = new Vector2(1200, 1080);
                corner.localScale = Vector3.one * .26f;
                corner.anchoredPosition = new Vector2(-12, 12);
                parent = corner;
            }
            var go = AddressableLoadManager.Instantiate(UIManager.inst.AR_RouletteUI,
                AddressableLoadManager.ManageType.Stage, parent);
            var view = go.AddComponent<RelayWheelView>();
            view.spectatorCanvas = overlay;
            current = view;
            view.Init(state);
        }

        private void Init(RelayRouletteState state)
        {
            tile = NetworkEventSession.Tile;
            round = state.Round;
            spinner = NetworkEventSession.Self == state.Spinner;
            localSpinStart = Time.time - state.Playhead;
            heading = RelayRoulette.PlayerName(state.Spinner);
            levelLabel = Loc.Format("MD_RelayWheelView_Level", RelayRoulette.Level(round));
            wheel = GetComponent<UI_MiniGame_Roulette>();
            wheel.enabled = false; // Suppress the prefab's local random animation, input and reward.
            title = GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(label =>
                label.GetComponent<Localize>()?.Term == "UI/MiniGame/Roulette/Title" ||
                label.text == ScriptLocalization.UI_MiniGame_Roulette.Title);
            if (title != null)
            {
                title.fontSizeMin = 18;
                title.fontSizeMax = title.fontSize;
                title.enableAutoSizing = true;
                title.enableWordWrapping = false;
                title.overflowMode = TextOverflowModes.Ellipsis;
            }
            // Advance the original animator on the shared clock, including its default opening state.
            wheel.MyAni.speed = 0f;
            wheel.MyAni.Update(0f);
            BuildFace(state);
            wheel.StopBtn.onClick = new Button.ButtonClickedEvent();
            wheel.StopBtn.onClick.AddListener(StopWheel);
            wheel.StopBtn.gameObject.SetActive(spinner);
            GetComponent<Image>().raycastTarget = spinner;
            if (!spinner)
            {
                GetComponent<Image>().enabled = false;
                foreach (var selectable in GetComponentsInChildren<Selectable>(true)) selectable.interactable = false;
                foreach (var graphic in GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
                foreach (var raycaster in GetComponentsInChildren<GraphicRaycaster>(true)) raycaster.enabled = false;
            }
            Draw(state);
        }

        private void OnDestroy()
        {
            if (spectatorCanvas != null) Destroy(spectatorCanvas);
        }

        private void BuildFace(RelayRouletteState state)
        {
            var main = (RectTransform)wheel.LED.parent;
            wheel.Effects[0].transform.parent.gameObject.SetActive(false);
            wheel.LED.gameObject.SetActive(false);
            face = RelayWheelFace.Create(main, state);

            var inventories = new[] { wheel.RewardInven_Normal, wheel.RewardInven_Uncommon, wheel.RewardInven_Rare,
                wheel.RewardInven_Unique, wheel.RewardInven_Legendary };
            int width = RelayRoulette.PrizeWidth(state);
            float iconRadius = face.Radius * 0.64f;
            for (int i = 0; i < inventories.Length; i++)
            {
                inventories[i].gameObject.SetActive(i < state.Prizes.Length);
                if (i >= state.Prizes.Length) continue;
                inventories[i].ItemView = true;
                var group = inventories[i].gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                inventories[i].CreateInven(new List<ItemBase> { ItemBase.GetItem(state.Prizes[i]) });
                inventories[i].transform.localPosition = RelayWheelFace.Direction((i + 0.5f) * width) * iconRadius;
            }
            int lossStart = state.Prizes.Length * width;
            var missIcon = main.Find("Icon");
            missIcon.gameObject.SetActive(lossStart < RelayRoulette.Circle);
            missIcon.localPosition = RelayWheelFace.Direction((lossStart + RelayRoulette.Circle) * 0.5f) * iconRadius;
            var marker = new GameObject("Relay pointer", typeof(RectTransform), typeof(RelayWheelPointer)).GetComponent<RelayWheelPointer>();
            marker.raycastTarget = false;
            pointer = marker.rectTransform;
            pointer.SetParent(face.transform, false);
            pointer.sizeDelta = face.rectTransform.sizeDelta;
        }

        private void StopWheel()
        {
            if (!spinner || !wheel.StopBtn.interactable || NetworkEventSession.Pending) return;
            requestedTick = displayedTick;
            pressedAt = Time.time;
            NetworkEventSession.Submit("stop", key: displayedTick.ToString(), slot: round);
        }

        internal static bool TryGetTick(RelayRouletteState state, out int tick)
        {
            tick = -1;
            if (current == null || current.tile != NetworkEventSession.Tile || current.round != state.Round ||
                current.shownTime < RelayRoulette.AllowStop) return false;
            tick = current.displayedTick;
            return true;
        }

        private void LateUpdate()
        {
            var state = NetworkEventSession.State as RelayRouletteState;
            if (NetworkEventSession.Tile != tile || state == null || !state.Spinning || state.Round != round)
            {
                Destroy(gameObject);
                return;
            }
            // Sample the last displayed frame for gamepad input, just as the UI click does.
            if (spinner && wheel.StopBtn.interactable && GamepadManager.IsPad && Input.GetKeyDown(GamepadManager.XBOX_A_KEY))
                StopWheel();
            Draw(state);
        }

        private void Draw(RelayRouletteState state)
        {
            bool landed = state.BrakeAt >= 0;
            float elapsed = state.Playhead;
            if (landed)
            {
                displayedTick = RelayRoulette.LandingTick(state);
                float sinceStop = spinner && requestedTick == displayedTick ? Time.time - pressedAt : elapsed - state.BrakeAt;
                float outro = sinceStop - RelayRoulette.CloseDelay;
                if (outro >= 0 && !closing)
                {
                    wheel.MyAni.Play("Close", 0, 0f);
                    closing = true;
                }
                if (closing && outro > closeTime)
                {
                    AdvanceAnimator(outro - closeTime, 1f);
                    closeTime = outro;
                }
            }
            else if (requestedTick < 0 || !NetworkEventSession.Pending)
            {
                requestedTick = -1;
                // Host snapshots can arrive unevenly. Once started, the spinner follows the
                // native animation on its own clock and sends the tick actually on screen.
                float next = Mathf.Max(shownTime, spinner ? Time.time - localSpinStart : elapsed);
                if (shownTime < RelayRoulette.IntroDuration)
                    AdvanceAnimator(Mathf.Min(next, RelayRoulette.IntroDuration) - shownTime, 1.5f);
                if (next >= RelayRoulette.IntroDuration)
                {
                    if (!fastMotion)
                    {
                        wheel.MyAni.Play(state.AlternateMotion ? "On2" : "On");
                        fastMotion = true;
                    }
                    // Match the native casino's Difficulty == 2 animation speed at every relay tier.
                    AdvanceAnimator(next - Mathf.Max(shownTime, RelayRoulette.IntroDuration), 16.5f);
                }
                shownTime = next;
                float angle = Mathf.Repeat(-wheel.Bar.localEulerAngles.z, 360f);
                displayedTick = Mathf.Min(RelayRoulette.Circle - 1, (int)(angle * (RelayRoulette.Circle / 360f)));
            }
            // Close animates the native bar back to rest, while the winning sector stays lit.
            pointer.localRotation = closing ? wheel.Bar.localRotation :
                Quaternion.Euler(0f, 0f, -(displayedTick + 0.5f) * (360f / RelayRoulette.Circle));
            face.Highlight(RelayRoulette.PrizeAt(state, displayedTick));
            wheel.StopBtn.interactable = spinner && shownTime >= RelayRoulette.AllowStop && !landed && !NetworkEventSession.Pending;
            if (landed && resultLabel == null)
                resultLabel = state.Result == null ? Loc.Text("MD_RelayWheelView_NoPrize") : Loc.Format("MD_RelayWheelView_Received", ItemBase.GetItem(state.Result).GetName);
            wheel.RewardText.text = landed ? (state.Result == null ? "×" : "!") : levelLabel;
            if (title != null) title.text = landed ? resultLabel : heading;
        }

        private void AdvanceAnimator(float delta, float speed)
        {
            wheel.MyAni.speed = speed;
            wheel.MyAni.Update(delta);
            wheel.MyAni.speed = 0f;
        }
    }
}
