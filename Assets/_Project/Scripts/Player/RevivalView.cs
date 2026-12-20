using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ThereIsNoGhostHere.Player
{
    internal sealed class RevivalView : MonoBehaviour
    {
        private MedkitRevival revival;
        private PlayerInteractor interactor;
        private RectTransform panel;
        private RectTransform indicator;
        private RectTransform zone;
        private Image barImage;
        private Text timeText;
        private Text feedbackText;
        private Text hint;
        private Font font;

        internal static RevivalView Create(MedkitRevival revival)
        {
            var root = new GameObject("Medkit Revival HUD", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            var view = root.AddComponent<RevivalView>();
            view.revival = revival;
            view.interactor = revival.GetComponent<PlayerInteractor>();
            view.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            view.Build(root.transform);
            return view;
        }

        private void Build(Transform root)
        {
            panel = MakeRect(root, "Timing Panel", new Vector2(524, 212), Vector2.zero);
            AddImage(panel, new Color(.04f, .07f, .09f, .96f), true);
            AddText(panel, "Title", "Medkit revival", 27, new Vector2(430, 33), new Vector2(0, 76));
            timeText = AddText(panel, "Remaining", "", 18, new Vector2(430, 27), new Vector2(0, 43));
            var bar = MakeRect(panel, "Timing Bar", new Vector2(410, 34), new Vector2(0, 4));
            barImage = AddImage(bar, new Color(.13f, .22f, .28f), true);
            var trigger = bar.gameObject.AddComponent<EventTrigger>();
            var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            click.callback.AddListener(data =>
            {
                if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left)
                    revival.RequestClick();
            });
            trigger.triggers.Add(click);
            zone = MakeRect(bar, "Success Zone", new Vector2(410 * revival.ZoneWidth, 34), Vector2.zero);
            AddImage(zone, new Color(.25f, .59f, .39f), false);
            indicator = MakeRect(bar, "Indicator", new Vector2(4, 42), Vector2.zero);
            AddImage(indicator, new Color(1f, .87f, .58f), false);
            feedbackText = AddText(panel, "Feedback", "", 16, new Vector2(430, 24), new Vector2(0, -30));

            var cancel = MakeRect(panel, "Cancel Button", new Vector2(142, 32), new Vector2(0, -73));
            var cancelImage = AddImage(cancel, new Color(.19f, .27f, .32f), true);
            var button = cancel.gameObject.AddComponent<Button>();
            button.targetGraphic = cancelImage;
            button.onClick.AddListener(revival.RequestCancel);
            AddText(cancel, "Cancel Label", "Cancel  [Esc]", 15, cancel.sizeDelta, Vector2.zero);
            hint = AddText(root, "Revival Hint", "", 19, new Vector2(380, 30), new Vector2(0, -116));
            panel.gameObject.SetActive(false);
            hint.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            bool active = revival.IsReviving && revival.IsAlive;
            panel.gameObject.SetActive(active);
            if (active)
            {
                timeText.text = $"{revival.SecondsLeft:0.0} s remaining";
                indicator.anchoredPosition = new Vector2(Mathf.Lerp(-203f, 203f, revival.Indicator), 0);
                barImage.raycastTarget = revival.ClickAvailable;
                feedbackText.text = revival.Feedback switch
                {
                    1 => "Good timing",
                    -1 => "Miss  ·  +5 s",
                    _ => "Click the bar as the indicator enters the green zone"
                };
                feedbackText.color = revival.Feedback switch
                {
                    1 => new Color(.55f, 1f, .70f),
                    -1 => new Color(1f, .55f, .50f),
                    _ => Color.white
                };
                hint.gameObject.SetActive(false);
                return;
            }

            bool success = revival.IsAlive && revival.ShowSuccess;
            bool prompt = ThereIsNoGhostHere.Input.LocalPlayerSettings.Current.hints && revival.IsAlive && interactor.CurrentTarget is MedkitRevival target && revival.CanPromptFor(target);
            hint.gameObject.SetActive(success || prompt);
            hint.text = success ? "Revival successful" : $"[{revival.GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().Hint("InteractHold")}] Revive with Medkit";
            hint.color = success ? new Color(.55f, 1f, .70f) : Color.white;
        }

        private Text AddText(Transform parent, string name, string value, int size, Vector2 dimensions, Vector2 position)
        {
            var text = MakeRect(parent, name, dimensions, position).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform MakeRect(Transform parent, string name, Vector2 dimensions, Vector2 position)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Image AddImage(RectTransform target, Color color, bool raycast)
        {
            var image = target.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }
    }
}
