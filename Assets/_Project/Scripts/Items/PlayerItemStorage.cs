using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Networking;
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
        private const int PocketSlotCount = 3;
        internal const int LighterSlot = 2;
        [SerializeField] private Sprite[] pocketIcons;

        private PlayerInputReader input;
        private PlayerLook look;
        private PlayerStateController state;
        private BookReadingSession bookReading;
        private MedkitRevival revival;
        private bool IsGameplayModalActive => ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked || (bookReading != null && bookReading.IsModalActive) ||
            (revival != null && revival.IsReviving);
        private float nextThrowTime;
        private NetworkList<NetworkObjectReference> pocketItems;
        private PocketHud pocketHud;
        private KamHouseRestriction houseRestriction;
        private WorldItem pendingInventoryDrop;
        private bool pendingPocketDrops;
        private float nextStateDropAttempt;

        public int PocketCapacity => PocketSlotCount;
        internal bool ShowPocketHud => IsSpawned && IsOwner && !state.IsDead && !IsGameplayModalActive;
        internal bool ShowFlashlight => ShowPocketHud && state.IsAlive && SelectedPocketIndex == 1;
        public int SelectedPocketIndex { get; private set; }
        internal int ServerSelectedPocketIndex { get; private set; }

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
            bookReading = GetComponent<BookReadingSession>();
            revival = GetComponent<MedkitRevival>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            nextThrowTime = 0f;
            SelectedPocketIndex = 0;
            ServerSelectedPocketIndex = 0;
            if (IsOwner && IsClient && !Application.isBatchMode)
                pocketHud = PocketHud.Create(this, pocketIcons);
            if (IsServer)
            {
                houseRestriction = FindFirstObjectByType<KamHouseRestriction>();
                pendingInventoryDrop = null;
                pendingPocketDrops = false;
                pocketItems.Clear();
                for (int i = 0; i < PocketSlotCount; i++)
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
            if (pocketHud != null)
                Destroy(pocketHud.gameObject);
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

            if (HasInventoryItem)
                pendingInventoryDrop = InventoryItem;
            pendingPocketDrops = current == PlayerState.Dead;
            ReleaseStateItems();
        }

        private void ReleaseStateItems()
        {
            nextStateDropAttempt = Time.unscaledTime + .5f;
            Physics.SyncTransforms();
            Vector3 feet = transform.position;
            if (TryGetComponent<CharacterController>(out var controller) && controller.enabled)
                feet.y = controller.bounds.min.y;

            if (pendingInventoryDrop != InventoryItem)
                pendingInventoryDrop = null;

            bool inside = houseRestriction != null && houseRestriction.ContainsFootprint(feet);
            if (pendingInventoryDrop != null && TryDropStateItem(pendingInventoryDrop, feet, inside))
            {
                inventoryItem.Value = EmptySlot;
                pendingInventoryDrop = null;
            }

            if (!pendingPocketDrops)
                return;

            pendingPocketDrops = false;
            for (int i = 0; i < pocketItems.Count; i++)
            {
                if (!HasPocketItem(i))
                    continue;

                if (TryDropStateItem(GetPocketItem(i), feet, inside))
                    pocketItems[i] = EmptySlot;
                else
                    pendingPocketDrops = true;
            }
        }

        private bool TryDropStateItem(WorldItem item, Vector3 feet, bool keepInside)
        {
            if (item == null || !item.TryDropNear(NetworkObject, feet, keepInside))
                return false;

            // Subsequent slots must see the newly enabled collider.
            Physics.SyncTransforms();
            return true;
        }

        private void Update()
        {
            if (IsServer && IsSpawned && !NetworkManager.ShutdownInProgress &&
                (pendingInventoryDrop != null || pendingPocketDrops) && Time.unscaledTime >= nextStateDropAttempt)
                ReleaseStateItems();

            if (!IsSpawned || !IsOwner || !state.IsAlive || IsGameplayModalActive || !input.GameplayInputEnabled)
                return;

            int previousPocketIndex = SelectedPocketIndex;
            if (input.SelectPocket1Pressed && PocketCapacity >= 1)
                SelectedPocketIndex = 0;
            else if (input.SelectPocket2Pressed && PocketCapacity >= 2)
                SelectedPocketIndex = 1;
            else if (input.SelectPocket3Pressed && PocketCapacity >= 3)
                SelectedPocketIndex = 2;

            if (previousPocketIndex != SelectedPocketIndex)
                SelectPocketRpc(RoundPreparation.GameplayRequestRoundId, SelectedPocketIndex);

            if (input.GeneralInteractPressed && InventoryItem is { IsSacred: true } sacredMilk)
                RequestSpreadMilkRpc(RoundPreparation.GameplayRequestRoundId, new NetworkObjectReference(sacredMilk.NetworkObject));

            if (input.ThrowInventoryPressed && HasInventoryItem)
                RequestThrowInventoryRpc(RoundPreparation.GameplayRequestRoundId, look.Pitch);
            if (input.ThrowPocketItemPressed && HasPocketItem(SelectedPocketIndex))
                RequestThrowPocketRpc(RoundPreparation.GameplayRequestRoundId, SelectedPocketIndex, look.Pitch);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestThrowInventoryRpc(ulong roundId, float pitch, RpcParams rpcParams = default)
        {
            if (RoundPreparation.IsCurrentGameplayRequest(roundId) &&
                TryThrow(InventoryItem, pitch, rpcParams.Receive.SenderClientId))
                inventoryItem.Value = EmptySlot;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestThrowPocketRpc(ulong roundId, int index, float pitch, RpcParams rpcParams = default)
        {
            if (RoundPreparation.IsCurrentGameplayRequest(roundId) && index == ServerSelectedPocketIndex &&
                TryThrow(GetPocketItem(index), pitch, rpcParams.Receive.SenderClientId))
                pocketItems[index] = EmptySlot;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void SelectPocketRpc(ulong roundId, int index, RpcParams rpcParams = default)
        {
            if (IsServer && IsSpawned && rpcParams.Receive.SenderClientId == OwnerClientId &&
                RoundPreparation.IsCurrentGameplayRequest(roundId) &&
                state.IsAlive && !IsGameplayModalActive && index >= 0 && index < PocketCapacity)
                ServerSelectedPocketIndex = index;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestSpreadMilkRpc(ulong roundId, NetworkObjectReference expectedItem, RpcParams rpcParams = default)
        {
            if (!IsServer || !IsSpawned || rpcParams.Receive.SenderClientId != OwnerClientId ||
                !RoundPreparation.IsCurrentGameplayRequest(roundId) || IsGameplayModalActive ||
                !expectedItem.TryGet(out var item, NetworkManager) ||
                InventoryItem == null || InventoryItem.NetworkObject != item)
                return;

            ThereIsNoGhostHere.Rituals.RitualCircle.Active?.TrySpread(NetworkObject, this, InventoryItem);
        }

        internal void ConsumeRevivalMedkit(WorldItem medkit)
        {
            if (!IsServer || medkit == null || InventoryItem != medkit || medkit.Carrier != NetworkObject ||
                medkit.Data.ItemId != "medkit" || !medkit.Data.IsSingleUse)
                return;

            inventoryItem.Value = EmptySlot;
            medkit.NetworkObject.Despawn();
        }

        internal void ConsumeRitualInventory(WorldItem item)
        {
            inventoryItem.Value = EmptySlot;
            item.NetworkObject.Despawn();
        }

        private void OnGUI()
        {
            if (IsSpawned && IsOwner && state.IsAlive && input.GameplayInputEnabled &&
                InventoryItem is { IsSacred: true } &&
                GetComponent<PlayerRoleController>().IsField)
                if (LocalPlayerSettings.Current.hints)
                    GUI.Label(new Rect(Screen.width * .5f - 140f, Screen.height * .62f, 280, 24),
                        $"[{input.Hint("InteractHold")}] Spread Sacred Milk");
        }

        private bool TryThrow(WorldItem item, float pitch, ulong senderId)
        {
            if (!IsServer || !IsSpawned || senderId != OwnerClientId ||
                IsGameplayModalActive || !state.IsAlive || throwOrigin == null || Time.unscaledTime < nextThrowTime ||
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

        internal bool TryReleaseInventoryAtBoundary(Vector3 feet)
        {
            if (!IsServer || !HasInventoryItem)
                return true;

            WorldItem item = InventoryItem;
            if (item == null || !item.TryDropNear(NetworkObject, feet, keepInside: true))
                return false;

            inventoryItem.Value = EmptySlot;
            Physics.SyncTransforms();
            return true;
        }

        internal bool TryPlaceRitualItem(Vector3 position, Quaternion rotation)
        {
            WorldItem item = InventoryItem;
            if (!IsServer || IsGameplayModalActive || !state.IsAlive ||
                item == null || !item.TryPlaceInRitual(NetworkObject, position, rotation))
                return false;

            inventoryItem.Value = EmptySlot;
            return true;
        }

        internal bool TryRetrieveRitualItem(WorldItem item)
        {
            if (!IsServer || IsGameplayModalActive || !state.IsAlive || HasInventoryItem ||
                item == null || !item.TryRetrieveFromRitual(NetworkObject))
                return false;

            inventoryItem.Value = new NetworkObjectReference(item.NetworkObject);
            return true;
        }

        internal bool CanStore(WorldItem item) => TryFindStorageSlot(item, out _);

        private bool TryFindStorageSlot(WorldItem item, out int pocketIndex)
        {
            pocketIndex = -1;
            if (!IsSpawned || !isActiveAndEnabled || !NetworkObject.IsPlayerObject || IsGameplayModalActive ||
                item == null || !item.isActiveAndEnabled || !item.IsInWorld || item.GhostUseBusy ||
                item.NetworkManager != NetworkManager ||
                item.OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId ||
                item.Data == null || !state.IsAlive ||
                !TryGetComponent<PlayerRoleController>(out var role))
                return false;

            bool field = role.IsField || role.IsUnassigned;
            if (item.Data.Category == ItemCategory.Inventory)
                return field && !HasInventoryItem && (!IsServer || item.CanPickUpAcrossBoundary(transform.position));

            if (item.Data.Category != ItemCategory.Pocket || (!field && !(role.IsKam && item.Data.CanBeCarriedByKam)))
                return false;

            pocketIndex = item.Data.ItemId switch
            {
                "walkie_talkie" => 0,
                "flashlight" => 1,
                "lighter" => LighterSlot,
                _ => -1
            };
            return pocketIndex >= 0 && pocketIndex < pocketItems.Count && pocketItems[pocketIndex].Equals(EmptySlot);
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
