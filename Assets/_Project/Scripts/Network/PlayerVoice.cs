using System;
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Networking
{
    [DisallowMultipleComponent]
    public sealed class PlayerVoice : NetworkBehaviour
    {
        private const int SampleRate = 16000;
        private const int FrameSize = 320; // 20 ms mono PCM16
        private readonly short[] encoded = new short[FrameSize];
        private double nextFrameTime;

#if !UNITY_SERVER
        [SerializeField, Min(0)] private float fullVolumeDistance = 2f;
        private uint receivedSequence;
        private uint localRevision;
        private bool privatePlayback;
#endif
        [SerializeField, Min(1)] private float proximityRange = 15f;
        private PlayerRoleController role;
        private PlayerStateController state;
        private PlayerItemStorage storage;
        private AstralSession astral;
        private KamTasks tasks;
        private uint sentSequence;
        private uint serverSequence;

        private SpectatorController spectator;
        private PlayerVoice serverTarget;
        private PlayerVoice localTarget;
        private uint targetRevision;
        private uint targetPermission;
        private readonly NetworkVariable<ulong> privateRecipient = new(ulong.MaxValue);
        private readonly NetworkVariable<uint> permissionVersion = new();

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            role = GetComponent<PlayerRoleController>();
            state = GetComponent<PlayerStateController>();
            storage = GetComponent<PlayerItemStorage>();
            astral = GetComponent<AstralSession>();
            tasks = FindFirstObjectByType<KamTasks>();
            spectator = GetComponent<SpectatorController>();
            state.StateChanged += StateChanged;
            astral.AstralStateChanged += AstralChanged;
            if (IsOwner && IsClient) spectator.TargetChanged += TargetChanged;
#if !UNITY_SERVER
            input = GetComponent<PlayerInputReader>();
            permissionVersion.OnValueChanged += PermissionChanged;
#endif
        }

        private bool InRound => IsSpawned && isActiveAndEnabled && state != null &&
            role != null && (role.IsKam || role.IsField) && astral != null &&
            RoundPreparation.Current != null && RoundPreparation.Current.IsSpawned &&
            !RoundPreparation.GameplayBlocked;

        private bool Eligible => CanListen && astral.CanTransmitVoice;
        private bool CanListen => InRound && (state.IsAlive || (role.IsField && state.IsDowned));
        private bool Watching => InRound && state.IsDead && role.IsField;

        private void StateChanged(PlayerState previous, PlayerState current)
        {
            if (!state.IsDead) serverTarget = null;
            InvalidateVoice();
        }

        private void AstralChanged(bool active) => InvalidateVoice();

        private void InvalidateVoice()
        {
            if (IsServer && IsSpawned) permissionVersion.Value++;
#if !UNITY_SERVER
            radioLatched = false;
            StopCapture();
            if (speaker != null) ResetPlayback();
            if (IsOwner || (IsClient && NetworkManager.LocalClient?.PlayerObject != null &&
                NetworkManager.LocalClient.PlayerObject.GetComponent<SpectatorController>().SpectatedClientId == OwnerClientId))
                ClearLocalStreams();
#endif
        }

        private void TargetChanged(ulong? id)
        {
#if !UNITY_SERVER
            StopCapture();
            ClearLocalStreams();
            localTarget = null;
            if (id.HasValue)
                foreach (var player in NetworkManager.SpawnManager.SpawnedObjectsList)
                    if (player.IsPlayerObject && player.OwnerClientId == id.Value)
                    {
                        localTarget = player.GetComponent<PlayerVoice>();
                        break;
                    }
            if (Watching && IsOwner && NetworkManager.IsListening && !NetworkManager.ShutdownInProgress)
                SelectTargetRpc(RoundPreparation.GameplayRequestRoundId, ++localRevision, id ?? ulong.MaxValue);
#endif
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SelectTargetRpc(ulong round, uint revision, ulong id, RpcParams request = default)
        {
            if (!Watching || request.Receive.SenderClientId != OwnerClientId ||
                !RoundPreparation.IsCurrentGameplayRequest(round) ||
                !AcceptSequence(revision, ref targetRevision)) return;
            permissionVersion.Value++;
            privateRecipient.Value = ulong.MaxValue;
            serverTarget = null;
            if (NetworkManager.ConnectedClients.TryGetValue(id, out var peer) && peer.PlayerObject != null)
            {
                var candidate = peer.PlayerObject.GetComponent<PlayerVoice>();
                if (ValidTarget(candidate))
                {
                    serverTarget = candidate;
                    targetPermission = candidate.permissionVersion.Value;
                    privateRecipient.Value = candidate.NetworkObjectId;
                }
            }
        }

        private bool ValidTarget(PlayerVoice candidate) =>
            candidate != null && candidate != this && candidate.CanListen && candidate.state.IsAlive && candidate.role.IsField &&
            candidate.NetworkObject.IsPlayerObject && candidate.GetComponent<PlayerMovement>() != null;

        private PlayerVoice Perspective()
        {
            if (CanListen) return this;
            if (!Watching) return null;
            if (IsServer)
            {
                if (!ValidTarget(serverTarget) || targetPermission != serverTarget.permissionVersion.Value ||
                    !NetworkManager.ConnectedClients.TryGetValue(serverTarget.OwnerClientId, out var peer) ||
                    peer.PlayerObject != serverTarget.NetworkObject) return null;
                return serverTarget;
            }
            return ValidTarget(localTarget) && spectator.SpectatedClientId == localTarget.OwnerClientId ? localTarget : null;
        }

        private bool PrivateRoute(PlayerVoice recipient) =>
            Watching && ValidTarget(recipient) && privateRecipient.Value == recipient.NetworkObjectId;

        private bool HasRadio
        {
            get
            {
                var item = storage != null ? storage.GetPocketItem(0) : null;
                return item != null && item.IsSpawned && item.Data.ItemId == "walkie_talkie";
            }
        }

        private bool CanRoute(PlayerVoice other, bool radio)
        {
            if (!Eligible || other == null || !other.CanListen)
                return false;
            if (other == this) return !radio && role.IsField;
            if (radio) return role.IsKam != other.role.IsKam && HasRadio && other.HasRadio;
            return role.IsField && other.role.IsField &&
                Vector3.Distance(transform.position, other.transform.position) < proximityRange;
        }

        private static bool AcceptSequence(uint incoming, ref uint previous)
        {
            if (unchecked((int)(incoming - previous)) <= 0) return false;
            previous = incoming;
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner, Delivery = RpcDelivery.Unreliable)]
        private void SubmitFrameRpc(ulong round, uint version, uint revision, uint sequence, bool proximity, bool radio,
            short[] frame, RpcParams request = default)
        {
            if (!IsServer || (!Eligible && !Watching) || version != permissionVersion.Value || request.Receive.SenderClientId != OwnerClientId ||
                !RoundPreparation.IsCurrentGameplayRequest(round) || (!proximity && !radio) ||
                frame == null || frame.Length != FrameSize) return;

            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextFrameTime - .08 || !AcceptSequence(sequence, ref serverSequence)) return;
            nextFrameTime = Math.Max(now, nextFrameTime) + .02;
            if (Watching)
            {
                var recipient = Perspective();
                if (!proximity || radio || revision != targetRevision || !PrivateRoute(recipient)) return;
                ReceiveFrameRpc(round, version, sequence, recipient.NetworkObjectId,
                    recipient.permissionVersion.Value, recipient.targetRevision, true, false, false, frame,
                    RpcTarget.Single(recipient.OwnerClientId, RpcTargetUse.Temp));
                return;
            }

            bool interference = tasks != null && tasks.IsSpawned &&
                tasks.GetState(KamTaskType.RemoveRadioStatic) != KamTaskState.Inactive;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                if (client.PlayerObject == null || client.ClientId == OwnerClientId) continue;
                var listener = client.PlayerObject.GetComponent<PlayerVoice>();
                if (listener == null) continue;
                var perspective = listener.Perspective();
                bool viaRadio = radio && CanRoute(perspective, true);
                if (!viaRadio && !(proximity && CanRoute(perspective, false))) continue;
                ReceiveFrameRpc(round, version, sequence, perspective.NetworkObjectId,
                    perspective.permissionVersion.Value, listener.targetRevision, false, viaRadio, viaRadio && interference, frame,
                    RpcTarget.Single(client.ClientId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server, Delivery = RpcDelivery.Unreliable)]
        private void ReceiveFrameRpc(ulong round, uint version, uint sequence, ulong perspectiveId,
            uint listenerVersion, uint revision, bool isPrivate, bool radio, bool interference,
            short[] frame, RpcParams target = default)
        {
#if !UNITY_SERVER
            if (!IsClient || IsOwner || !Application.isFocused || frame == null ||
                frame.Length != FrameSize || !RoundPreparation.IsCurrentGameplayRequest(round)) return;
            var local = NetworkManager.LocalClient.PlayerObject;
            if (local == null || version != permissionVersion.Value) return;
            var receiver = local.GetComponent<PlayerVoice>();
            if (receiver == null || receiver.localRevision != revision) return;
            var perspective = receiver.Perspective();
            if (isPrivate ? !PrivateRoute(receiver) : !CanRoute(perspective, radio)) return;
            if (perspective == null || perspective.NetworkObjectId != perspectiveId ||
                perspective.permissionVersion.Value != listenerVersion ||
                !AcceptSequence(sequence, ref receivedSequence)) return;
            listenerVoice = perspective;
            localReceiver = receiver;
            if (bufferedFrames > 0 && (playingRadio != radio || privatePlayback != isPrivate)) ResetPlayback();
            privatePlayback = isPrivate;
            playingRadio = radio;
            PlayFrame(frame, interference);
#endif
        }

#if !UNITY_SERVER
        private void PermissionChanged(uint previous, uint current)
        {
            if (speaker != null) ResetPlayback();
        }

        private PlayerInputReader input;
        private PlayerVoice listenerVoice;
        private PlayerVoice localReceiver;

        private static void ClearLocalStreams()
        {
            foreach (var voice in FindObjectsByType<PlayerVoice>(FindObjectsSortMode.None))
                if (voice.speaker != null && voice.bufferedFrames > 0) voice.ResetPlayback();
        }
        private bool radioLatched;
        private bool playingRadio;
        private float filtered;
        private readonly System.Random noise = new System.Random();
        private double retryAfter;
        private AudioClip microphone;
        private string device;
        private float[] samples;
        private int readPosition;
        private double lastPoll;
        private AudioSource speaker;
        private AudioClip playback;
        private readonly float[] decoded = new float[FrameSize];
        private int writePosition;
        private int bufferedFrames;
        private double lastPacket;

        public bool IsCapturing => microphone != null;

        private bool StartCapture(string deviceName = null)
        {
            if (!IsSpawned || !IsClient || !IsOwner || !isActiveAndEnabled ||
                !Application.isFocused || Microphone.devices.Length == 0)
                return false;
            if (IsCapturing) return device == deviceName;

            device = deviceName;
            microphone = Microphone.Start(device, true, 1, SampleRate);
            if (microphone == null) return false;
            if (microphone.frequency != SampleRate)
            {
                StopCapture();
                return false;
            }
            samples = new float[FrameSize * microphone.channels];
            readPosition = 0;
            lastPoll = Time.realtimeSinceStartupAsDouble;
            return true;
        }

        public void StopCapture()
        {
            if (microphone == null) return;
            Microphone.End(device);
            Destroy(microphone);
            microphone = null;
            samples = null;
            Array.Clear(encoded, 0, encoded.Length);
        }

        private void Update()
        {
            if (bufferedFrames > 0)
            {
                if (!Application.isFocused || localReceiver == null || localReceiver.Perspective() != listenerVoice ||
                    (privatePlayback ? !PrivateRoute(localReceiver) : !CanRoute(listenerVoice, playingRadio)) ||
                    Time.realtimeSinceStartupAsDouble - lastPacket > .2)
                    ResetPlayback();
                else
                    UpdateVolume();
            }

            var settings = LocalPlayerSettings.Current;
            if (!IsOwner || !IsClient || !Application.isFocused ||
                (!Eligible && !(Watching && PrivateRoute(Perspective()))) ||
                !settings.microphoneEnabled || settings.muted || input == null || input.PauseOpen || !input.isActiveAndEnabled)
            {
                radioLatched = false;
                StopCapture();
                return;
            }

            bool proximity = role.IsField && (settings.proximity == ProximityMode.OpenMic ||
                (settings.proximity == ProximityMode.PushToTalk && input.ProximityVoice.IsPressed()));
            if (Watching || !HasRadio || settings.radio != RadioMode.Toggle) radioLatched = false;
            else if (input.RadioVoice.WasPressedThisFrame()) radioLatched = !radioLatched;
            bool radio = !Watching && HasRadio && (radioLatched ||
                (settings.radio == RadioMode.PushToTalk && input.RadioVoice.IsPressed()));
            string selected = string.IsNullOrEmpty(settings.microphone) ? null : settings.microphone;
            if (device != selected || (!radio && !proximity)) StopCapture();
            if (!radio && !proximity) return;
            if (!IsCapturing)
            {
                if (Time.unscaledTimeAsDouble < retryAfter) return;
                if ((selected != null && System.Array.IndexOf(Microphone.devices, selected) < 0) ||
                    !StartCapture(selected)) retryAfter = Time.unscaledTimeAsDouble + 2;
                return;
            }
            if (!Microphone.IsRecording(device))
            {
                StopCapture();
                retryAfter = Time.unscaledTimeAsDouble + 2;
                return;
            }

            int position = Microphone.GetPosition(device);
            if (position < 0) return;
            double now = Time.realtimeSinceStartupAsDouble;
            int available = (position - readPosition + microphone.samples) % microphone.samples;
            if (now - lastPoll > .1 || available > 5 * FrameSize)
            {
                readPosition = position;
                available = 0;
            }
            lastPoll = now;
            while (available >= FrameSize)
            {
                if (!microphone.GetData(samples, readPosition))
                {
                    StopCapture();
                    return;
                }
                Encode(samples, microphone.channels, encoded);
                bool active = HasSpeech(encoded, settings.sensitivity);
                if (active)
                    SubmitFrameRpc(RoundPreparation.GameplayRequestRoundId, permissionVersion.Value, localRevision, ++sentSequence, proximity, radio, encoded);
                readPosition = (readPosition + FrameSize) % microphone.samples;
                available -= FrameSize;
            }
        }

        private static void Encode(float[] input, int channels, short[] output)
        {
            for (int i = 0; i < FrameSize; i++)
            {
                float sum = 0;
                for (int c = 0; c < channels; c++)
                    sum += input[i * channels + c];
                output[i] = (short)Mathf.RoundToInt(Mathf.Clamp(sum / channels, -1f, 1f) * 32767f);
            }
        }

        private static bool HasSpeech(short[] frame, float sensitivity)
        {
            float energy = 0;
            for (int i = 0; i < frame.Length; i++)
            {
                float value = frame[i] / 32768f;
                energy += value * value;
            }
            return energy * sensitivity * sensitivity > frame.Length * .0001f;
        }

        private void UpdateVolume()
        {
            float gain = 1f;
            if (!playingRadio && !privatePlayback)
            {
                float distance = Vector3.Distance(transform.position, listenerVoice.transform.position);
                gain -= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
                    Mathf.Min(fullVolumeDistance, proximityRange - .01f), proximityRange, distance));
            }
            speaker.volume = gain;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            radioLatched = false;
            StopCapture();
            if (speaker != null) ResetPlayback();
        }

        private void ResetPlayback()
        {
            speaker.Stop();
            filtered = 0;
            playback.SetData(new float[playback.samples], 0);
            bufferedFrames = 0;
            writePosition = 0;
        }

        private void PlayFrame(short[] frame, bool interference)
        {
            if (speaker == null)
            {
                speaker = gameObject.AddComponent<AudioSource>();
                speaker.outputAudioMixerGroup = ClientPresentation.VoiceGroup;
                speaker.playOnAwake = false;
                speaker.loop = true;
                speaker.dopplerLevel = 0;
                speaker.rolloffMode = AudioRolloffMode.Custom;
                speaker.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0, 1, 1));
                playback = AudioClip.Create("Voice", SampleRate, 1, SampleRate, false);
                speaker.clip = playback;
            }
            if (speaker.isPlaying)
            {
                int lead = (writePosition - speaker.timeSamples + SampleRate) % SampleRate;
                if (lead == 0 || lead > 8 * FrameSize) ResetPlayback();
            }
            speaker.spatialBlend = playingRadio || privatePlayback ? 0f : 1f;
            UpdateVolume();
            for (int i = 0; i < FrameSize; i++)
            {
                float value = frame[i] / 32768f;
                if (playingRadio)
                {
                    filtered += (value - filtered) * (interference ? .12f : .65f);
                    value = interference ? filtered * .45f + (float)(noise.NextDouble() - .5) * .25f : filtered;
                }
                decoded[i] = value;
            }
            playback.SetData(decoded, writePosition);
            writePosition = (writePosition + FrameSize) % SampleRate;
            lastPacket = Time.realtimeSinceStartupAsDouble;
            if (bufferedFrames < 3 && ++bufferedFrames == 3)
                speaker.Play();
        }

        private void OnDisable()
        {
            radioLatched = false;
            StopCapture();
            if (speaker != null) ResetPlayback();
        }
#endif

        public override void OnNetworkDespawn()
        {
            if (state != null) state.StateChanged -= StateChanged;
            if (astral != null) astral.AstralStateChanged -= AstralChanged;
            if (spectator != null) spectator.TargetChanged -= TargetChanged;
            serverTarget = localTarget = null;
            targetRevision = 0;
            sentSequence = serverSequence = 0;
#if !UNITY_SERVER
            permissionVersion.OnValueChanged -= PermissionChanged;
            localRevision = receivedSequence = 0;
#endif
            nextFrameTime = 0;
#if !UNITY_SERVER
            radioLatched = false;
            StopCapture();
            if (speaker != null)
            {
                speaker.Stop();
                Destroy(speaker);
                Destroy(playback);
                speaker = null;
                playback = null;
                bufferedFrames = writePosition = 0;
            }
#endif
            base.OnNetworkDespawn();
        }
    }
}
