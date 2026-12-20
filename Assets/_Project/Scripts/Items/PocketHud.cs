using UnityEngine;
using UnityEngine.UI;

namespace ThereIsNoGhostHere.Items
{
    internal sealed class PocketHud : MonoBehaviour
    {
        private static readonly Color Empty = new(.24f, .27f, .31f, .62f);
        private static readonly Color Selected = new(.96f, .78f, .35f);
        private static readonly Color[] IconColors = { new(.40f, .92f, .68f), new(.62f, .84f, 1f), new(1f, .60f, .28f) };
        private readonly Image[] icons = new Image[3];
        private readonly Outline[] outlines = new Outline[3];
        private PlayerItemStorage storage;
        private CanvasGroup visibility;
        private Light flashlight;

        internal static PocketHud Create(PlayerItemStorage owner, Sprite[] sprites)
        {
            var root = new GameObject("Pocket HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            var hud = root.AddComponent<PocketHud>();
            hud.storage = owner;
            hud.visibility = root.GetComponent<CanvasGroup>();
            hud.visibility.blocksRaycasts = false;
            hud.visibility.interactable = false;
            var camera = owner.GetComponentInChildren<Camera>(true);
            if (camera != null)
            {
                var beam = new GameObject("Pocket Flashlight");
                beam.transform.SetParent(camera.transform, false);
                hud.flashlight = beam.AddComponent<Light>();
                hud.flashlight.type = LightType.Spot;
                hud.flashlight.spotAngle = 48f;
                hud.flashlight.intensity = 3f;
                hud.flashlight.range = 12f;
                hud.flashlight.enabled = false;
            }
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (int i = 0; i < hud.icons.Length; i++)
            {
                var slot = CreateRect("Pocket " + (i + 1), root.transform, new Vector2(.5f, 0f),
                    new Vector2((i - 1) * 66f, 50f), new Vector2(56f, 56f));
                var frame = slot.gameObject.AddComponent<Image>();
                frame.color = new Color(.06f, .08f, .10f, .84f);
                frame.raycastTarget = false;
                var outline = slot.gameObject.AddComponent<Outline>();
                outline.effectColor = Selected;
                outline.effectDistance = new Vector2(2f, -2f);
                outline.useGraphicAlpha = false;
                hud.outlines[i] = outline;

                var image = CreateRect("Icon", slot, new Vector2(.5f, .5f), Vector2.up * 3f,
                    new Vector2(33f, 33f)).gameObject.AddComponent<Image>();
                image.sprite = sprites != null && i < sprites.Length ? sprites[i] : null;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.enabled = image.sprite != null;
                hud.icons[i] = image;

                var number = CreateRect("Key", slot, Vector2.zero, new Vector2(9f, 10f),
                    new Vector2(15f, 18f)).gameObject.AddComponent<Text>();
                number.font = font;
                number.fontSize = 14;
                number.alignment = TextAnchor.MiddleCenter;
                number.raycastTarget = false;
                number.text = (i + 1).ToString();
            }

            return hud;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private void OnDestroy()
        {
            if (flashlight != null)
                Destroy(flashlight.gameObject);
        }

        private void LateUpdate()
        {
            visibility.alpha = storage.ShowPocketHud ? 1f : 0f;
            var torch = storage.GetPocketItem(1);
            bool disabled = torch != null && torch.IsFlashlightDisabled;
            if (flashlight != null)
                flashlight.enabled = storage.ShowFlashlight && torch != null && !disabled;
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i].color = i == 1 && disabled ? Color.gray : storage.HasPocketItem(i) ? IconColors[i] : Empty;
                outlines[i].enabled = storage.SelectedPocketIndex == i;
            }
        }
    }
}
