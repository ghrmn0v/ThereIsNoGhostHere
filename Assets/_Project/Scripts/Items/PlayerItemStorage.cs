using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class PlayerItemStorage : NetworkBehaviour
    {
        private static readonly NetworkObjectReference EmptySlot = new((NetworkObject)null);
        private readonly NetworkVariable<NetworkObjectReference> inventoryItem = new(
            EmptySlot, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public bool HasInventoryItem => !inventoryItem.Value.Equals(EmptySlot);
        public WorldItem InventoryItem =>
            IsSpawned && HasInventoryItem && inventoryItem.Value.TryGet(out var item, NetworkManager)
                ? item.GetComponent<WorldItem>()
                : null;

        public override void OnNetworkPreDespawn()
        {
            if (IsServer && !NetworkManager.ShutdownInProgress && HasInventoryItem)
            {
                var item = InventoryItem;
                if (item != null)
                    item.RecoverToSpawn(NetworkObject);

                inventoryItem.Value = EmptySlot;
            }

            base.OnNetworkPreDespawn();
        }

        internal bool CanStore(WorldItem item)
        {
            return IsSpawned && isActiveAndEnabled && NetworkObject.IsPlayerObject &&
                   !HasInventoryItem && item != null && item.isActiveAndEnabled &&
                   item.IsInWorld && item.NetworkManager == NetworkManager &&
                   item.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId &&
                   item.Data != null && item.Data.UsesInventorySlot &&
                   TryGetComponent<PlayerStateController>(out var state) && state.IsAlive &&
                   TryGetComponent<PlayerRoleController>(out var role) &&
                   (role.IsField || role.IsUnassigned);
        }

        internal bool TryPickUp(WorldItem item)
        {
            if (!IsServer || !CanStore(item))
                return false;

            var itemReference = new NetworkObjectReference(item.NetworkObject);
            if (!item.TrySetCarrier(NetworkObject))
                return false;

            inventoryItem.Value = itemReference;
            return true;
        }
    }
}
