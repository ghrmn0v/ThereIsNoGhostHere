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
        [SerializeField, Min(1)] private int pocketCapacity = 3;

        private PlayerInputReader input;
        private PlayerLook look;
        private PlayerStateController state;
        private float nextThrowTime;
        private NetworkList<NetworkObjectReference> pocketItems;

        public int PocketCapacity => IsSpawned ? pocketItems.Count : Mathf.Max(1, pocketCapacity);
        public int SelectedPocketIndex { get; private set; }

        public int PocketItemCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < PocketCapacity; i++)
                    if (HasPocketItem(i))
                        count++;
                return count;
            }
        }

        public bool HasPocketItem(int index) =>
            IsSpawned && index >= 0 && index < pocketItems.Count && !pocketItems[index].Equals(EmptySlot);

        public WorldItem GetPocketItem(int index) =>
            HasPocketItem(index) && pocketItems[index].TryGet(out var item, NetworkManager)
                ? item.GetComponent<WorldItem>()
                : null;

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
            pocketItems = new NetworkList<NetworkObjectReference>();
            input = GetComponent<PlayerInputReader>();
            look = GetComponent<PlayerLook>();
            state = GetComponent<PlayerStateController>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            nextThrowTime = 0f;
            SelectedPocketIndex = 0;
            if (IsServer)
            {
                pocketItems.Clear();
                for (int i = 0; i < Mathf.Max(1, pocketCapacity); i++)
                    pocketItems.Add(EmptySlot);
                state.StateChanged += OnPlayerStateChanged;
            }
            inventoryItem.OnValueChanged += OnInventoryChanged;
            UpdateHeldPresentation();
        }

        public override void OnNetworkPreDespawn()
        {
            if (IsServer && !NetworkManager.ShutdownInProgress)
            {
                InventoryItem?.RecoverToSpawn(NetworkObject);
                inventoryItem.Value = EmptySlot;
                for (int i = 0; i < pocketItems.Count; i++)
                {
                    GetPocketItem(i)?.RecoverToSpawn(NetworkObject);
                    pocketItems[i] = EmptySlot;
                }
            }

            base.OnNetworkPreDespawn();
        }

        public override void OnNetworkDespawn()
        {
            if (state != null)
                state.StateChanged -= OnPlayerStateChanged;
            inventoryItem.OnValueChanged -= OnInventoryChanged;
            UpdateHeldPresentation();
            base.OnNetworkDespawn();
        }

        private void OnPlayerStateChanged(PlayerState previous, PlayerState current)
        {
            if (!IsServer || !IsSpawned || NetworkManager.ShutdownInProgress ||
                previous == current || current == PlayerState.Alive)
                return;

            Physics.SyncTransforms();
            Vector3 feet = transform.position;
            if (TryGetComponent<CharacterController>(out var controller) && controller.enabled)
                feet.y = controller.bounds.min.y;

            if (HasInventoryItem && TryDropItem(InventoryItem, feet, "Inventory"))
                inventoryItem.Value = EmptySlot;

            if (current != PlayerState.Dead)
                return;

            for (int i = 0; i < pocketItems.Count; i++)
            {
                if (HasPocketItem(i) && TryDropItem(GetPocketItem(i), feet, $"Pocket {i + 1}"))
                    pocketItems[i] = EmptySlot;
            }
        }

        private bool TryDropItem(WorldItem item, Vector3 feet, string slot)
        {
            if (item != null && item.TryDropNear(NetworkObject, feet))
            {
                // Make the newly enabled collider visible to the next slot's placement query.
                Physics.SyncTransforms();
                return true;
            }

            Debug.LogError($"[ItemDrop] Failed to release {slot} for player {OwnerClientId}. Slot retained.", this);
            return false;
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner || !input.GameplayInputEnabled)
                return;

            if (input.SelectPocket1Pressed && PocketCapacity >= 1)
                SelectedPocketIndex = 0;
            else if (input.SelectPocket2Pressed && PocketCapacity >= 2)
                SelectedPocketIndex = 1;
            else if (input.SelectPocket3Pressed && PocketCapacity >= 3)
                SelectedPocketIndex = 2;

            if (!state.IsAlive)
                return;

            if (input.ThrowInventoryPressed && HasInventoryItem)
                RequestThrowInventoryRpc(look.Pitch);
            if (input.ThrowPocketItemPressed && HasPocketItem(SelectedPocketIndex))
                RequestThrowPocketRpc(SelectedPocketIndex, look.Pitch);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestThrowInventoryRpc(float pitch, RpcParams rpcParams = default)
        {
            if (TryThrow(InventoryItem, pitch, rpcParams.Receive.SenderClientId))
                inventoryItem.Value = EmptySlot;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestThrowPocketRpc(int index, float pitch, RpcParams rpcParams = default)
        {
            if (TryThrow(GetPocketItem(index), pitch, rpcParams.Receive.SenderClientId))
                pocketItems[index] = EmptySlot;
        }

        private bool TryThrow(WorldItem item, float pitch, ulong senderId)
        {
            if (!IsServer || !IsSpawned || senderId != OwnerClientId ||
                !state.IsAlive || throwOrigin == null || Time.unscaledTime < nextThrowTime ||
                float.IsNaN(pitch) || float.IsInfinity(pitch) || Mathf.Abs(pitch) > look.MaxPitch)
                return false;

            if (item == null || !item.IsSpawned || item.Carrier != NetworkObject ||
                item.OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId)
                return false;

            var direction = transform.rotation * Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward;
            nextThrowTime = Time.unscaledTime + throwCooldown;
            return item.TryThrow(NetworkObject, throwOrigin.position, direction, releaseDistance);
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

        internal bool CanStore(WorldItem item) => TryFindStorageSlot(item, out _);

        private bool TryFindStorageSlot(WorldItem item, out int pocketIndex)
        {
            pocketIndex = -1;
            if (!IsSpawned || !isActiveAndEnabled || !NetworkObject.IsPlayerObject ||
                item == null || !item.isActiveAndEnabled || !item.IsInWorld ||
                item.NetworkManager != NetworkManager ||
                item.OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId ||
                item.Data == null || !state.IsAlive ||
                !TryGetComponent<PlayerRoleController>(out var role))
                return false;

            bool field = role.IsField || role.IsUnassigned;
            if (item.Data.Category == ItemCategory.Inventory)
                return field && !HasInventoryItem;

            if (item.Data.Category != ItemCategory.Pocket || (!field && !(role.IsKam && item.Data.CanBeCarriedByKam)))
                return false;

            for (int i = 0; i < pocketItems.Count; i++)
            {
                if (pocketItems[i].Equals(EmptySlot))
                {
                    pocketIndex = i;
                    return true;
                }
            }

            return false;
        }

        internal bool TryPickUp(WorldItem item)
        {
            if (!IsServer || !TryFindStorageSlot(item, out var pocketIndex))
                return false;

            var itemReference = new NetworkObjectReference(item.NetworkObject);
            if (!item.TrySetCarrier(NetworkObject))
                return false;

            if (pocketIndex >= 0)
                pocketItems[pocketIndex] = itemReference;
            else
                inventoryItem.Value = itemReference;
            return true;
        }
    }
}
