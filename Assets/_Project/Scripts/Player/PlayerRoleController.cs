
using System;
using UnityEngine;
using Unity.Netcode;

namespace ThereIsNoGhostHere.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerRoleController : NetworkBehaviour
    {
        private NetworkVariable<PlayerRole> _role = new(
            PlayerRole.Unassigned,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        public PlayerRole CurrentRole => _role.Value;

        public bool IsUnassigned =>
            CurrentRole == PlayerRole.Unassigned;

        public bool IsKam =>
            CurrentRole == PlayerRole.Kam;

        public bool IsField =>
            CurrentRole == PlayerRole.Field;

        public event Action<PlayerRole, PlayerRole>
            RoleChanged;

        public override void OnNetworkSpawn()
        {
            _role.OnValueChanged += OnRoleChanged;
        }

        public bool TrySetRole(PlayerRole newRole)
        {
            if (!IsServer || !IsSpawned)
                return false;

            if (!Enum.IsDefined(typeof(PlayerRole), newRole))
                return false;

            if (_role.Value == newRole)
                return false;

            _role.Value = newRole;

            return true;
        }

        private void OnRoleChanged(
            PlayerRole previous,
            PlayerRole current)
        {
            RoleChanged?.Invoke(previous, current);
        }

        public override void OnNetworkDespawn()
        {
            _role.OnValueChanged -= OnRoleChanged;

            base.OnNetworkDespawn();
        }
    }
}
