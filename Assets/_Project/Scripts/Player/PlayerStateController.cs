using System;
using UnityEngine;
using Unity.Netcode;

namespace ThereIsNoGhostHere.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerStateController : NetworkBehaviour
    {
        private NetworkVariable<PlayerState> _state = new(
            PlayerState.Alive,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public PlayerState CurrentState => _state.Value;

        public bool IsAlive =>
            CurrentState == PlayerState.Alive;

        public bool IsDowned =>
            CurrentState == PlayerState.Downed;

        public bool IsDead =>
            CurrentState == PlayerState.Dead;

        public event Action<PlayerState, PlayerState>
            StateChanged;

        public override void OnNetworkSpawn()
        {
            _state.OnValueChanged += OnStateChanged;
        }

        public bool TrySetState(PlayerState newState)
        {
            if (!IsServer || !IsSpawned)
                return false;

            if (!Enum.IsDefined(typeof(PlayerState), newState))
                return false;

            if (_state.Value == newState)
                return false;

            _state.Value = newState;

            return true;
        }

        private void OnStateChanged(
            PlayerState previous,
            PlayerState current)
        {
            StateChanged?.Invoke(previous, current);
        }

        public override void OnNetworkDespawn()
        {
            _state.OnValueChanged -= OnStateChanged;

            base.OnNetworkDespawn();
        }
    }
}
