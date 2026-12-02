using UnityEngine;

namespace ThereIsNoGhostHere.Items
{
    [CreateAssetMenu(fileName = "NewItemData", menuName = "There Is No Ghost Here/Items/Item Data")]
    public sealed class ItemData : ScriptableObject
    {
        [SerializeField, Tooltip("Unique item type ID. Keep it unchanged after other content references it.")]
        private string itemId = string.Empty;

        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private ItemCategory category;

        [SerializeField, Tooltip("Whether this item type is eligible for ghost manipulation in the world.")]
        private bool ghostManipulable;

        [SerializeField] private bool isRitualItem;

        [SerializeField, Tooltip("Whether an instance of this item type can become sacred.")]
        private bool isSacredCapable;

        [SerializeField] private bool isSingleUse;
        [SerializeField] private bool canBeCarriedByKam;

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public ItemCategory Category => category;
        public bool UsesInventorySlot => category == ItemCategory.Inventory;
        public bool GhostManipulable => ghostManipulable;
        public bool IsRitualItem => isRitualItem;
        public bool IsSacredCapable => isSacredCapable;
        public bool IsSingleUse => isSingleUse;
        public bool CanBeCarriedByKam => canBeCarriedByKam;
    }
}
