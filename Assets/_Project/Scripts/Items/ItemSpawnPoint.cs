using UnityEngine;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    public sealed class ItemSpawnPoint : MonoBehaviour
    {
        [SerializeField] private string floor;
        [SerializeField] private string room;
        [SerializeField, Tooltip("Leave empty for random indoor items.")]
        private ItemData startingEquipment;

        public string Location => $"{floor}/{room}/{name}";
        public ItemData StartingEquipment => startingEquipment;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = startingEquipment == null ? Color.white : Color.yellow;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.15f, 0.15f);
        }
    }
}
