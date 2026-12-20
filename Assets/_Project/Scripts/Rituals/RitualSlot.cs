using ThereIsNoGhostHere.Interaction;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    public sealed class RitualSlot : MonoBehaviour, IInteractable
    {
        private RitualCircle circle;
        private WorldItem placedItem;
        internal WorldItem PlacedItem => placedItem;
        internal RitualCircle Circle => circle;

        internal void RemoveMissingItem()
        {
            if (placedItem != null && placedItem.IsSpawned)
                return;

            placedItem = null;
            circle.SetOccupied(slotIndex, false);
        }

        internal void ClearAfterAction(bool consume)
        {
            if (placedItem != null && placedItem.IsSpawned)
            {
                if (consume)
                    placedItem.NetworkObject.Despawn();
                else
                    placedItem.ReleaseFromRitual();
            }
            placedItem = null;
            circle.SetOccupied(slotIndex, false);
        }
        private Material hologramMaterial;
        private WorldItem previewItem;
        private GameObject preview;
        private int slotIndex;

        public InteractionType InteractionType => InteractionType.Press;
        public bool IsVisibleTo(NetworkObject player) => RitualCircle.IsField(player);

        internal void Initialize(RitualCircle owner, Material material, int index)
        {
            circle = owner;
            hologramMaterial = material;
            slotIndex = index;
        }

        public bool CanInteract(NetworkObject player)
        {
            if (circle == null || !circle.IsServer || !circle.IsSpawned || circle.ActionStarted ||
                !IsVisibleTo(player) || !player.TryGetComponent(out PlayerStateController state) || !state.IsAlive ||
                !player.TryGetComponent(out PlayerItemStorage storage))
                return false;

            if (placedItem != null)
                return !storage.HasInventoryItem && placedItem.IsSpawned && placedItem.IsRitualPlaced;

            WorldItem item = storage.InventoryItem;
            return item != null && item.IsSpawned && item.Carrier == player &&
                   item.Data != null && item.Data.IsRitualItem && item.Data.UsesInventorySlot;
        }

        public void Interact(NetworkObject player)
        {
            if (!CanInteract(player))
                return;

            var storage = player.GetComponent<PlayerItemStorage>();
            if (placedItem != null)
            {
                if (storage.TryRetrieveRitualItem(placedItem))
                {
                    placedItem = null;
                    circle.SetOccupied(slotIndex, false);
                    circle.OnSlotsChanged();
                }
                return;
            }

            WorldItem item = storage.InventoryItem;
            if (storage.TryPlaceRitualItem(transform.position, circle.transform.rotation))
            {
                placedItem = item;
                circle.SetOccupied(slotIndex, true);
                circle.OnItemPlaced(item);
            }
        }

        private void LateUpdate()
        {
            var player = circle.NetworkManager.LocalClient?.PlayerObject;
            WorldItem item = null;
            if (!circle.IsOccupied(slotIndex) && IsVisibleTo(player) &&
                ReferenceEquals(player.GetComponent<PlayerInteractor>().CurrentTarget, this))
            {
                WorldItem inventory = player.GetComponent<PlayerItemStorage>().InventoryItem;
                if (inventory != null && inventory.Data != null && inventory.Data.IsRitualItem)
                    item = inventory;
            }

            if (item == previewItem)
                return;

            if (preview != null)
                Destroy(preview);
            previewItem = item;
            if (item == null || hologramMaterial == null)
                return;

            MeshFilter source = item.GetComponentInChildren<MeshFilter>(true);
            if (source == null)
                return;

            preview = new GameObject("RitualItemPreview");
            preview.transform.SetParent(transform, false);
            preview.transform.localPosition = Vector3.up * .10f;
            preview.transform.localScale = source.transform.lossyScale;
            preview.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            preview.AddComponent<MeshRenderer>().sharedMaterial = hologramMaterial;
        }
    }
}
