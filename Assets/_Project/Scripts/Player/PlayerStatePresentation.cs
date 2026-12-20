using UnityEngine;
using UnityEngine.UI;

namespace ThereIsNoGhostHere.Player
{
    internal sealed class PlayerStatePresentation : MonoBehaviour
    {
        private PlayerStateController player;
        private MedkitRevival revival;
        private SpectatorController spectator;
        private bool displayedSpectating;
        private bool displayedReceiving;
        private Text label;
        private TextMesh marker;
        private Camera viewerCamera;
        private GameObject panel;
        private int displayedSeconds = -1;
        private PlayerState displayedState = PlayerState.Alive;

        internal static PlayerStatePresentation Create(PlayerStateController owner)
        {
            var root = owner.IsOwner
                ? new GameObject("Player State HUD", typeof(RectTransform))
                : new GameObject("Player State Marker");
            root.layer = owner.gameObject.layer;
            var view = root.AddComponent<PlayerStatePresentation>();
            view.player = owner;
            view.revival = owner.GetComponent<MedkitRevival>();
            view.spectator = owner.GetComponent<SpectatorController>();
            if (owner.IsOwner)
                view.CreateHud();
            else
            {
                root.transform.SetParent(owner.transform, false);
                root.transform.localPosition = Vector3.up * 1.35f;
                view.marker = root.AddComponent<TextMesh>();
                view.marker.text = "DOWNED";
                view.marker.anchor = TextAnchor.MiddleCenter;
                view.marker.characterSize = .055f;
                view.marker.fontSize = 36;
                view.marker.color = new Color(1f, .69f, .31f);
                view.marker.GetComponent<MeshRenderer>().enabled = false;
            }
            return view;
        }

        private void CreateHud()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);

            panel = new GameObject("State Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .65f);
            rect.sizeDelta = new Vector2(360f, 86f);
            rect.anchoredPosition = Vector2.zero;
            var background = panel.GetComponent<Image>();
            background.color = new Color(.06f, .08f, .10f, .88f);
            background.raycastTarget = false;

            var textObject = new GameObject("State Label", typeof(RectTransform), typeof(Text));
            textObject.transform.SetParent(panel.transform, false);
            var textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            label = textObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 23;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            panel.SetActive(false);
        }

        private void LateUpdate()
        {
            if (player == null || !player.IsSpawned)
                return;

            if (marker != null)
            {
                marker.GetComponent<MeshRenderer>().enabled = player.IsDowned;
                if (player.IsDowned)
                {
                    if (viewerCamera == null)
                    {
                        var viewer = player.NetworkManager.LocalClient?.PlayerObject;
                        if (viewer != null)
                            viewerCamera = viewer.GetComponentInChildren<Camera>();
                    }
                    if (viewerCamera != null)
                        marker.transform.rotation = viewerCamera.transform.rotation;
                }
                return;
            }

            PlayerState state = player.CurrentState;
            int remaining = player.IsDowned ? Mathf.CeilToInt((float)player.DownedSecondsRemaining) : -1;
            bool receiving = player.IsDowned && revival != null && revival.IsReceivingRevival;
            bool spectating = spectator != null && spectator.IsSpectating;
            if (displayedState == state && displayedSeconds == remaining && displayedReceiving == receiving &&
                displayedSpectating == spectating)
                return;

            displayedState = state;
            displayedReceiving = receiving;
            displayedSeconds = remaining;
            displayedSpectating = spectating;
            panel.SetActive(!spectating && state != PlayerState.Alive);
            label.color = state == PlayerState.Downed ? new Color(1f, .72f, .33f) : new Color(1f, .53f, .50f);
            label.text = state == PlayerState.Downed
                ? $"DOWNED\n{remaining / 60:00}:{remaining % 60:00}" + (receiving ? "\nRevival in progress" : "")
                : "DEAD\nSpectator unavailable";
        }
    }
}
