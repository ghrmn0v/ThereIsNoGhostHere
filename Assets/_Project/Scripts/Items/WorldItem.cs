using ThereIsNoGhostHere.Interaction;
using Unity.Netcode;
using UnityEngine;
using GameInteractionType = ThereIsNoGhostHere.Interaction.InteractionType;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class WorldItem : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ItemData itemData;
        [SerializeField] private Renderer worldRenderer;
        [SerializeField] private Collider pickupCollider;

        private Vector3 originalSpawnPosition;
        private Quaternion originalSpawnRotation;
        private bool hasOriginalSpawnTransform;

        private static readonly NetworkObjectReference NoCarrier = new((NetworkObject)null);
        private readonly NetworkVariable<NetworkObjectReference> carrier = new(
            NoCarrier, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public ItemData Data => itemData;
        public GameInteractionType InteractionType => GameInteractionType.Press;
        public bool IsCarried => !carrier.Value.Equals(NoCarrier);
        public bool IsInWorld => IsSpawned && !IsCarried;
        public NetworkObject Carrier =>
            IsSpawned && IsCarried && carrier.Value.TryGet(out var player, NetworkManager)
                ? player
                : null;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                if (!hasOriginalSpawnTransform)
                {
                    originalSpawnPosition = transform.position;
                    originalSpawnRotation = transform.rotation;
                    hasOriginalSpawnTransform = true;
                }

                // A scene item can spawn again when the host starts a new session.
                if (IsCarried)
                {
                    transform.SetPositionAndRotation(originalSpawnPosition, originalSpawnRotation);
                    carrier.Value = NoCarrier;
                }
            }
            carrier.OnValueChanged += OnCarrierChanged;
            ApplyWorldPresentation();
        }

        public override void OnNetworkDespawn()
        {
            carrier.OnValueChanged -= OnCarrierChanged;
            base.OnNetworkDespawn();
        }

        public bool CanInteract(NetworkObject interactor)
        {
            return interactor != null &&
                   interactor.TryGetComponent<PlayerItemStorage>(out var storage) &&
                   storage.CanStore(this);
        }

        public void Interact(NetworkObject interactor)
        {
            if (IsServer && interactor != null &&
                interactor.TryGetComponent<PlayerItemStorage>(out var storage))
            {
                storage.TryPickUp(this);
            }
        }

        internal bool TrySetCarrier(NetworkObject player)
        {
            if (!IsServer || !IsInWorld || player == null || !player.IsSpawned)
                return false;

            carrier.Value = new NetworkObjectReference(player);
            return true;
        }

        internal void RecoverToSpawn(NetworkObject player)
        {
            if (!IsServer || !IsSpawned || !hasOriginalSpawnTransform || !IsCarried ||
                player == null || carrier.Value.NetworkObjectId != player.NetworkObjectId)
                return;

            transform.SetPositionAndRotation(originalSpawnPosition, originalSpawnRotation);
            RestoreSpawnTransformRpc(originalSpawnPosition, originalSpawnRotation);
            carrier.Value = NoCarrier;
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Server)]
        private void RestoreSpawnTransformRpc(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        private void OnCarrierChanged(NetworkObjectReference previous, NetworkObjectReference next)
        {
            ApplyWorldPresentation();
        }

        private void ApplyWorldPresentation()
        {
            bool visible = !IsCarried;
            if (worldRenderer != null)
                worldRenderer.enabled = visible;
            if (pickupCollider != null)
                pickupCollider.enabled = visible;
        }
    }
}
