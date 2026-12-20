using System;
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Interaction;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Networking;
using Unity.Netcode;
using UnityEngine;
using GameInteractionType = ThereIsNoGhostHere.Interaction.InteractionType;

namespace ThereIsNoGhostHere.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerItemStorage))]
    public sealed class MedkitRevival : NetworkBehaviour, IInteractable
    {
        internal const float BaseDuration = 20f;
        internal const float MinimumDuration = 10f;
        private const float TimingAdjustment = 5f;

        [SerializeField, Min(0.5f)] private float sweepSeconds = 2.4f;
        [SerializeField, Range(0.05f, 0.5f)] private float successZoneWidth = .20f;
        [SerializeField, Min(1)] private int consecutiveHitsRequired = 1;
        [SerializeField, Range(0f, 0.15f)] private float timingToleranceSeconds = .09f;

        private struct Attempt : INetworkSerializable, IEquatable<Attempt>
        {
            public uint Id;
            public double Started;
            public float Duration;
            public int LastSweep;
            public sbyte Feedback;
            public double SuccessUntil;

            public bool Equals(Attempt other) => Id == other.Id && Started == other.Started &&
                Duration == other.Duration && LastSweep == other.LastSweep && Feedback == other.Feedback &&
                SuccessUntil == other.SuccessUntil;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref Id);
                serializer.SerializeValue(ref Started);
                serializer.SerializeValue(ref Duration);
                serializer.SerializeValue(ref LastSweep);
                serializer.SerializeValue(ref Feedback);
                serializer.SerializeValue(ref SuccessUntil);
            }
        }

        private readonly NetworkVariable<Attempt> attempt = new(default,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> receivingRevival = new();
        private PlayerStateController state;
        private PlayerRoleController role;
        private PlayerItemStorage storage;
        private PlayerInteractor interactor;
        private PlayerMovement movement;
        private PlayerInputReader input;
        private PlayerLook look;
        private BookReadingSession book;
        private KamHouseRestriction boundary;
        private CharacterController body;
        private RevivalView view;

        private MedkitRevival target;
        private MedkitRevival incoming;
        private WorldItem reservedMedkit;
        private double reservedDownedDeadline;
        private uint nextAttemptId;
        private int correctStreak;

        public GameInteractionType InteractionType => GameInteractionType.GeneralPress;
        public bool IsReviving => IsSpawned && attempt.Value.Id != 0;
        public bool IsReceivingRevival => IsSpawned && receivingRevival.Value;

        // Phase 9 evaluates this on the server before targeting or hitting the reviver.
        public bool IsProtectedFromGhost => IsServer && IsReviving && IsAttemptValid(ServerNow)
            && ServerNow < attempt.Value.Started + attempt.Value.Duration;

        private double ServerNow => NetworkManager.ServerTime.Time;
        internal bool ShowSuccess => IsSpawned && ServerNow < attempt.Value.SuccessUntil;
        internal double SecondsLeft => IsReviving ? Math.Max(0d, attempt.Value.Started + attempt.Value.Duration - ServerNow) : 0d;
        internal float TotalDuration => attempt.Value.Duration;
        internal float ZoneWidth => successZoneWidth;
        internal sbyte Feedback => attempt.Value.Feedback;
        internal bool ClickAvailable => IsReviving && CurrentSweep(ServerNow) > attempt.Value.LastSweep;
        internal float Indicator => IsReviving ? SweepPosition(ServerNow, CurrentSweep(ServerNow)) : 0f;
        internal bool IsAlive => state.IsAlive;

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            role = GetComponent<PlayerRoleController>();
            storage = GetComponent<PlayerItemStorage>();
            interactor = GetComponent<PlayerInteractor>();
            movement = GetComponent<PlayerMovement>();
            input = GetComponent<PlayerInputReader>();
            look = GetComponent<PlayerLook>();
            book = GetComponent<BookReadingSession>();
            body = GetComponent<CharacterController>();
        }

        protected override void OnNetworkPostSpawn()
        {
            if (IsServer)
                boundary = FindFirstObjectByType<KamHouseRestriction>();
            if (IsOwner && IsClient && !Application.isBatchMode)
                view = RevivalView.Create(this);
            attempt.OnValueChanged += OnAttemptChanged;
        }

        public override void OnNetworkPreDespawn()
        {
            if (IsServer && !NetworkManager.ShutdownInProgress)
            {
                End(false);
                if (incoming != null)
                    incoming.End(false);
            }

            base.OnNetworkPreDespawn();
        }

        public override void OnNetworkDespawn()
        {
            attempt.OnValueChanged -= OnAttemptChanged;
            if (IsOwner && input.RevivalInputBlocked)
            {
                input.SetRevivalInputBlocked(false);
                look.SetModalCursor(input.AnyModalInputBlocked);
            }
            if (view != null)
                Destroy(view.gameObject);

            target = null;
            incoming = null;
            reservedMedkit = null;
            base.OnNetworkDespawn();
        }

        public bool CanInteract(NetworkObject player) =>
            player != null && player.TryGetComponent(out MedkitRevival reviver) &&
            reviver.CanStart(this);

        public void Interact(NetworkObject player)
        {
            if (player != null && player.TryGetComponent(out MedkitRevival reviver))
                reviver.TryBegin(this);
        }

        internal bool CanPromptFor(MedkitRevival candidate) =>
            candidate != null && candidate != this && candidate.IsSpawned && candidate.state.IsDowned &&
            candidate.role.IsField && !candidate.IsReceivingRevival && !IsReviving &&
            role.IsField && state.IsAlive && HasMedkit(storage.InventoryItem);

        private bool CanStart(MedkitRevival candidate) =>
            !ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked &&
            IsServer && IsSpawned && !NetworkManager.ShutdownInProgress && !book.IsModalActive &&
            CanPromptFor(candidate) && candidate.incoming == null &&
            candidate.state.DownedDeadline > ServerNow && CanReach(candidate);

        private bool TryBegin(MedkitRevival candidate)
        {
            if (!CanStart(candidate))
                return false;

            target = candidate;
            reservedMedkit = storage.InventoryItem;
            reservedDownedDeadline = candidate.state.DownedDeadline;
            candidate.incoming = this;
            candidate.receivingRevival.Value = true;
            correctStreak = 0;
            if (++nextAttemptId == 0)
                nextAttemptId++;
            attempt.Value = new Attempt
            {
                Id = nextAttemptId,
                Started = ServerNow,
                Duration = BaseDuration,
                LastSweep = -1
            };
            return true;
        }

        private bool HasMedkit(WorldItem item) => item != null && item.IsSpawned &&
            item.Carrier == NetworkObject && item.Data != null && item.Data.ItemId == "medkit" &&
            item.Data.UsesInventorySlot && item.Data.IsSingleUse;

        private bool CanReach(MedkitRevival candidate) =>
            candidate.NetworkManager == NetworkManager &&
            (boundary == null || boundary.ContainsFootprint(transform.position) ==
                boundary.ContainsFootprint(candidate.transform.position)) &&
            interactor.HasInteractionLineOfSight(candidate.NetworkObject, candidate.body.bounds.center);

        private bool IsAttemptValid(double now) =>
            IsSpawned && !NetworkManager.ShutdownInProgress && !RoundPreparation.GameplayBlocked &&
            role.IsField && state.IsAlive &&
            !book.IsModalActive && target != null && target.IsSpawned && target.incoming == this &&
            target.role.IsField && target.state.IsDowned && target.state.DownedDeadline == reservedDownedDeadline &&
            now < reservedDownedDeadline && storage.InventoryItem == reservedMedkit &&
            HasMedkit(reservedMedkit) && CanReach(target);

        private void Update()
        {
            if (!IsSpawned)
                return;

            if (IsOwner && IsReviving && input.CursorUnlockPressed)
                RequestCancel();

            if (!IsServer || !IsReviving || NetworkManager.ShutdownInProgress)
                return;

            double now = ServerNow;
            if (!IsAttemptValid(now))
            {
                End(false);
                return;
            }

            if (now < attempt.Value.Started + attempt.Value.Duration)
                return;

            bool revived = target.state.TryCompleteMedkitRevive(state);
            if (revived)
                storage.ConsumeRevivalMedkit(reservedMedkit);
            End(revived);
        }

        internal void CancelForRoundEnd()
        {
            if (IsServer && IsSpawned) End(false);
        }

        private void End(bool success)
        {
            if (!IsReviving)
                return;

            if (target != null && target.IsSpawned && target.incoming == this)
            {
                target.incoming = null;
                target.receivingRevival.Value = false;
            }

            target = null;
            reservedMedkit = null;
            reservedDownedDeadline = 0d;
            attempt.Value = new Attempt { SuccessUntil = success ? ServerNow + 3d : 0d };
        }

        private void OnAttemptChanged(Attempt previous, Attempt current)
        {
            bool active = current.Id != 0;
            if ((previous.Id != 0) == active)
                return;

            if (IsServer)
                movement.ClearModalMovementInput();
            if (IsOwner)
            {
                input.SetRevivalInputBlocked(active);
                look.SetModalCursor(input.AnyModalInputBlocked);
            }
        }

        internal void RequestClick()
        {
            if (IsOwner && ClickAvailable && state.IsAlive)
                TimingClickRpc(RoundPreparation.GameplayRequestRoundId, attempt.Value.Id, CurrentSweep(ServerNow));
        }

        internal void RequestCancel()
        {
            if (IsOwner && IsReviving)
                CancelRevivalRpc(RoundPreparation.GameplayRequestRoundId, attempt.Value.Id);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void CancelRevivalRpc(ulong roundId, uint id, RpcParams rpcParams = default)
        {
            if (IsServer && IsReviving && rpcParams.Receive.SenderClientId == OwnerClientId &&
                RoundPreparation.IsCurrentGameplayRequest(roundId) &&
                attempt.Value.Id == id && !NetworkManager.ShutdownInProgress)
                End(false);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void TimingClickRpc(ulong roundId, uint id, int sweep, RpcParams rpcParams = default)
        {
            if (!IsServer || !IsReviving || rpcParams.Receive.SenderClientId != OwnerClientId ||
                !RoundPreparation.IsCurrentGameplayRequest(roundId) || attempt.Value.Id != id)
                return;

            double now = ServerNow;
            Attempt current = attempt.Value;
            int serverSweep = CurrentSweep(now);
            if (now >= current.Started + current.Duration || sweep != serverSweep ||
                sweep <= current.LastSweep || !IsAttemptValid(now))
                return;

            float phase = SweepPosition(now, serverSweep);
            bool correct = Mathf.Abs(phase - .5f) <= successZoneWidth * .5f + timingToleranceSeconds / sweepSeconds;
            current.LastSweep = sweep;
            current.Feedback = correct ? (sbyte)1 : (sbyte)-1;

            if (!correct)
            {
                correctStreak = 0;
                current.Duration += TimingAdjustment;
            }
            else if (++correctStreak >= consecutiveHitsRequired)
            {
                correctStreak = 0;
                current.Duration = Mathf.Max(MinimumDuration, current.Duration - TimingAdjustment);
            }
            attempt.Value = current;
        }

        private int CurrentSweep(double now) =>
            Mathf.Max(0, (int)Math.Floor((now - attempt.Value.Started) / sweepSeconds));

        private float SweepPosition(double now, int sweep)
        {
            float phase = Mathf.Clamp01((float)((now - attempt.Value.Started) / sweepSeconds - sweep));
            return (sweep & 1) == 0 ? phase : 1f - phase;
        }
    }
}
