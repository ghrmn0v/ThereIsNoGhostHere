using System;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject), typeof(PlayerRoleController))]
    public class PlayerStateController : NetworkBehaviour
    {
        public const double DownedLifetimeSeconds = 120d;

        private readonly NetworkVariable<PlayerState> _state = new(PlayerState.Alive);
        private readonly NetworkVariable<double> downedDeadline = new();
        private PlayerRoleController role;
        private PlayerStatePresentation presentation;

        public PlayerState CurrentState => _state.Value;
        public bool IsAlive => CurrentState == PlayerState.Alive;
        public bool IsDowned => CurrentState == PlayerState.Downed;
        public bool IsDead => CurrentState == PlayerState.Dead;
        public double DownedDeadline => downedDeadline.Value;
        public double DownedSecondsRemaining => IsSpawned && IsDowned
            ? Math.Max(0d, DownedDeadline - NetworkManager.ServerTime.Time) : 0d;
        public event Action<PlayerState, PlayerState> StateChanged;

        private bool CanChangeState => IsServer && IsSpawned && NetworkObject.IsPlayerObject &&
            !NetworkManager.ShutdownInProgress;

        private void Awake() => role = GetComponent<PlayerRoleController>();

        public override void OnNetworkSpawn()
        {
            _state.OnValueChanged += OnStateChanged;
            if (IsClient && !Application.isBatchMode)
                presentation = PlayerStatePresentation.Create(this);
        }

        internal void ResetForPreparation()
        {
            if (!CanChangeState) return;
            downedDeadline.Value = 0d;
            _state.Value = PlayerState.Alive;
        }

        // Future attacks call this only after validating the hit on the server.
        public bool TryApplyDowningHit()
        {
            if (ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked ||
                !CanChangeState || !role.IsField || !IsAlive)
                return false;

            downedDeadline.Value = NetworkManager.ServerTime.Time + DownedLifetimeSeconds;
            _state.Value = PlayerState.Downed;
            return true;
        }

        // Phase 8B will call this after the authoritative Medkit attempt completes.
        internal bool TryCompleteMedkitRevive(PlayerStateController reviver)
        {
            return reviver != null && reviver != this && reviver.NetworkManager == NetworkManager &&
                reviver.CanChangeState && reviver.role.IsField && reviver.IsAlive && TryRevive();
        }

        private bool TryRevive()
        {
            if (!CanChangeState || !role.IsField || !IsDowned || DownedSecondsRemaining <= 0d)
                return false;

            downedDeadline.Value = 0d;
            _state.Value = PlayerState.Alive;
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryDebugDown() => TryApplyDowningHit();
        public bool TryDebugRevive() => TryRevive();
#endif

        private void Update()
        {
            if (ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked || !IsDowned || !CanChangeState || NetworkManager.ServerTime.Time < DownedDeadline)
                return;

            downedDeadline.Value = 0d;
            _state.Value = PlayerState.Dead;
        }

        private void OnStateChanged(PlayerState previous, PlayerState current) =>
            StateChanged?.Invoke(previous, current);

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= OnStateChanged;
            if (presentation != null)
                Destroy(presentation.gameObject);
            base.OnNetworkDespawn();
        }
    }
}
