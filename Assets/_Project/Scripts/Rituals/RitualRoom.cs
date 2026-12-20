using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    [DisallowMultipleComponent]
    public sealed class RitualRoom : MonoBehaviour
    {
        [SerializeField] private Bounds[] worldBounds;

        internal static bool Contains(Transform anchor, Vector3 feet) =>
            anchor != null && anchor.parent.TryGetComponent(out RitualRoom room) &&
            System.Array.Exists(room.worldBounds, bounds => bounds.Contains(feet));

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            if (worldBounds == null) return;
            foreach (Bounds bounds in worldBounds)
                Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
