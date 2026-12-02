using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class PlayerItemStorage : NetworkBehaviour
    {
        [SerializeField] private Transform throwOrigin;
        [SerializeField] private Renderer heldItemRenderer;
        [SerializeField, Min(.1f)] private float releaseDistance = .90f;
        [SerializeField, Min(0f)] private float throwCooldown = .30f;

        private PlayerInputReader input;
        private PlayerLook look;
        private PlayerStateController state;
        private float nextThrowTime;

        private static readonly NetworkObjectReference EmptySlot = new((NetworkObject)null);
        private readonly NetworkVariable<NetworkObjectReference> inventoryItem = new(
            EmptySlot, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public bool HasInventoryItem => !inventoryItem.Value.Equals(EmptySlot);
        public WorldItem InventoryItem =>
            IsSpawned && HasInventoryItem && inventoryItem.Value.TryGet(out var item, NetworkManager)
                ? item.GetComponent<WorldItem>()
                : null;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            look = GetComponent<PlayerLook>();
            state = GetComponent<PlayerStateController>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            nextThrowTime = 0f;
            inventoryItem.OnValueChanged += OnInventoryChanged;
            UpdateHeldPresentation();
        }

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

        public override void OnNetworkDespawn()
        {
            inventoryItem.OnValueChanged -= OnInventoryChanged;
            UpdateHeldPresentation();
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (IsSpawned && IsOwner && HasInventoryItem && state.IsAlive && input.ThrowInventoryPressed)
                RequestThrowInventoryRpc(look.Pitch);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestThrowInventoryRpc(float pitch, RpcParams rpcParams = default)
        {
            if (!IsServer || !IsSpawned || rpcParams.Receive.SenderClientId != OwnerClientId ||
                !state.IsAlive || throwOrigin == null || Time.unscaledTime < nextThrowTime ||
                float.IsNaN(pitch) || float.IsInfinity(pitch) || Mathf.Abs(pitch) > look.MaxPitch)
                return;

            var item = InventoryItem;
            if (item == null || !item.IsSpawned || item.Carrier != NetworkObject ||
                item.OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId)
                return;

            var direction = transform.rotation * Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;
            nextThrowTime = Time.unscaledTime + throwCooldown;
            if (item.TryThrow(NetworkObject, throwOrigin.position, direction, releaseDistance))
                inventoryItem.Value = EmptySlot;
        }

        private void OnInventoryChanged(NetworkObjectReference previous, NetworkObjectReference next)
        {
            UpdateHeldPresentation();
        }

        private void UpdateHeldPresentation()
        {
            if (heldItemRenderer != null)
                heldItemRenderer.enabled = IsSpawned && IsOwner && HasInventoryItem;
        }

        internal bool CanStore(WorldItem item)
        {
            return IsSpawned && isActiveAndEnabled && NetworkObject.IsPlayerObject &&
                   !HasInventoryItem && item != null && item.isActiveAndEnabled &&
                   item.IsInWorld && item.NetworkManager == NetworkManager &&
                   item.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId &&
                   item.Data != null && item.Data.UsesInventorySlot && state.IsAlive &&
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
