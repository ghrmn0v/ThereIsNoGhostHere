using System;
using ThereIsNoGhostHere.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ThereIsNoGhostHere.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerRoleController))]
    public sealed class SpectatorController : NetworkBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField, Min(1f)] private float pitchFollowSpeed = 18f;

        private PlayerStateController state;
        private PlayerRoleController role;
        private AudioListener playerListener;
        private Camera viewCamera;
        private AudioListener viewListener;
        private GameObject ui;
        private GameObject blackout;
        private Text label;
        private NetworkObject target;
        private PlayerMovement targetMovement;
        private Renderer targetBody;
        private bool targetBodyWasHidden;
        private bool previousCameraEnabled;
        private bool previousListenerEnabled;
        private bool audioPausedBySpectator;
        private float pitch;
        private float nextSearch;

        public bool IsSpectating => viewCamera != null;
        public ulong? SpectatedClientId => IsEligible(target) ? target.OwnerClientId : (ulong?)null;
        public event Action<ulong?> TargetChanged;

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            role = GetComponent<PlayerRoleController>();
            if (playerCamera != null)
                playerListener = playerCamera.GetComponent<AudioListener>();
        }

        protected override void OnNetworkPostSpawn()
        {
            if (!IsOwner || !IsClient || Application.isBatchMode || playerCamera == null)
                return;

            state.StateChanged += OnStateChanged;
            role.RoleChanged += OnRoleChanged;
            RefreshMode();
        }

        public override void OnNetworkDespawn()
        {
            state.StateChanged -= OnStateChanged;
            role.RoleChanged -= OnRoleChanged;
            Exit(restorePlayerView: false);
            UnpauseAudio();
            base.OnNetworkDespawn();
        }

        private void OnStateChanged(PlayerState before, PlayerState after) => RefreshMode();
        private void OnRoleChanged(PlayerRole before, PlayerRole after) => RefreshMode();

        private void RefreshMode()
        {
            if (IsOwner && IsClient && IsSpawned && state.IsDead && role.IsField)
            {
                if (!IsSpectating)
                    Enter();
            }
            else if (IsSpectating)
                Exit(restorePlayerView: true);
        }

        private void Enter()
        {
            previousCameraEnabled = playerCamera.enabled;
            previousListenerEnabled = playerListener != null && playerListener.enabled;
            playerCamera.enabled = false;
            if (playerListener != null)
                playerListener.enabled = false;

            var view = new GameObject("Local Spectator Camera");
            viewCamera = view.AddComponent<Camera>();
            viewCamera.CopyFrom(playerCamera);
            viewCamera.enabled = false;
            viewListener = view.AddComponent<AudioListener>();
            CreateUi();
            SetTarget(FindTarget(1));
        }

        private void Exit(bool restorePlayerView)
        {
            if (!IsSpectating)
                return;

            SetTarget(null);
            UnpauseAudio();
            viewCamera.enabled = false;
            viewListener.enabled = false;
            Destroy(viewCamera.gameObject);
            Destroy(ui);
            viewCamera = null;
            viewListener = null;
            if (restorePlayerView)
            {
                playerCamera.enabled = previousCameraEnabled;
                if (playerListener != null)
                    playerListener.enabled = previousListenerEnabled;
            }
        }

        private bool IsEligible(NetworkObject candidate) =>
            IsSpectating && candidate != null && candidate != NetworkObject && candidate.IsSpawned &&
            candidate.IsPlayerObject && candidate.TryGetComponent(out PlayerRoleController candidateRole) &&
            candidateRole.IsField && candidate.TryGetComponent(out PlayerStateController candidateState) &&
            candidateState.IsAlive && candidate.GetComponent<PlayerMovement>() != null;

        private NetworkObject FindTarget(int direction)
        {
            NetworkObject next = null;
            NetworkObject wrap = null;
            ulong pivot = target != null ? target.OwnerClientId : OwnerClientId;
            foreach (NetworkObject candidate in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (!IsEligible(candidate))
                    continue;

                ulong id = candidate.OwnerClientId;
                if (wrap == null || ComesBefore(id, wrap.OwnerClientId, direction))
                    wrap = candidate;

                if (target != null && ComesBefore(pivot, id, direction) &&
                    (next == null || ComesBefore(id, next.OwnerClientId, direction)))
                    next = candidate;
            }
            return next != null ? next : wrap;
        }

        private static bool ComesBefore(ulong a, ulong b, int direction) => direction > 0 ? a < b : a > b;

        private void SetTarget(NetworkObject next)
        {
            bool changed = !ReferenceEquals(target, next);
            if (targetBody != null)
                targetBody.forceRenderingOff = targetBodyWasHidden;
            targetBody = null;
            target = next;
            targetMovement = target != null ? target.GetComponent<PlayerMovement>() : null;
            if (targetMovement != null)
            {
                if (target.TryGetComponent(out PlayerVisualController visual))
                    targetBody = visual.BodyRenderer;
                if (targetBody != null)
                {
                    targetBodyWasHidden = targetBody.forceRenderingOff;
                    targetBody.forceRenderingOff = true;
                }
                pitch = targetMovement.ObserverPitch;
                UpdatePose();
                viewCamera.enabled = true;
                blackout.SetActive(false);
                UnpauseAudio();
                label.text = $"SPECTATING\nTeammate {target.OwnerClientId}  ·  Alive\n{GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().Hint("SpectatePrevious")} Previous     Next {GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().Hint("SpectateNext")}";
            }
            else
            {
                viewCamera.enabled = false;
                blackout.SetActive(true);
                if (!AudioListener.pause)
                {
                    AudioListener.pause = true;
                    audioPausedBySpectator = true;
                }
                label.text = "SPECTATING\nWaiting for an eligible teammate";
            }

            if (changed)
                TargetChanged?.Invoke(SpectatedClientId);
        }

        private void UnpauseAudio()
        {
            if (!audioPausedBySpectator)
                return;

            AudioListener.pause = false;
            audioPausedBySpectator = false;
        }

        private void LateUpdate()
        {
            if (!IsSpectating || !IsSpawned)
                return;

            if (!IsEligible(target))
            {
                if (!ReferenceEquals(target, null) || Time.unscaledTime >= nextSearch)
                {
                    nextSearch = Time.unscaledTime + .2f;
                    SetTarget(FindTarget(1));
                }
            }
            else if (!GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().PauseOpen)
            {
                var actions = GetComponent<ThereIsNoGhostHere.Input.PlayerInputReader>().RuntimeControls;
                if (actions["SpectatePrevious"].WasPressedThisFrame())
                    SetTarget(FindTarget(-1));
                else if (actions["SpectateNext"].WasPressedThisFrame())
                    SetTarget(FindTarget(1));
            }

            if (targetMovement == null)
                return;

            float blend = 1f - Mathf.Exp(-pitchFollowSpeed * Time.unscaledDeltaTime);
            pitch = Mathf.Lerp(pitch, targetMovement.ObserverPitch, blend);
            UpdatePose();
        }

        private void UpdatePose()
        {
            Quaternion rotation = target.transform.rotation * Quaternion.Euler(pitch, 0f, 0f);
            viewCamera.transform.SetPositionAndRotation(targetMovement.ObserverEyePosition, rotation);
        }

        private void CreateUi()
        {
            ui = new GameObject("Spectator HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = ui.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);

            blackout = new GameObject("Waiting Blackout", typeof(RectTransform), typeof(Image));
            var cover = blackout.GetComponent<RectTransform>();
            cover.SetParent(ui.transform, false);
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            cover.offsetMin = cover.offsetMax = Vector2.zero;
            var image = blackout.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;

            var caption = new GameObject("Spectator Status", typeof(RectTransform), typeof(Text));
            var rect = caption.GetComponent<RectTransform>();
            rect.SetParent(ui.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .10f);
            rect.sizeDelta = new Vector2(640f, 104f);
            label = caption.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 23;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            label.color = new Color(.9f, .95f, 1f);
            var shadow = caption.AddComponent<Shadow>();
            shadow.effectColor = Color.black;
            shadow.effectDistance = new Vector2(1f, -1f);
        }
    }
}
