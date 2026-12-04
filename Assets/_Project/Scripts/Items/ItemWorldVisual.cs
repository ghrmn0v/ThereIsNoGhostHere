using UnityEngine;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    public sealed class ItemWorldVisual : MonoBehaviour
    {
        [SerializeField] private LineRenderer categoryFrame;
        [SerializeField] private Material inventoryFrameMaterial;
        [SerializeField] private Material pocketFrameMaterial;
        [SerializeField] private ParticleSystem worldParticles;

        public void SetWorldVisible(ItemData item, bool visible)
        {
            if (categoryFrame != null)
            {
                if (item != null)
                    categoryFrame.sharedMaterial = item.Category == ItemCategory.Pocket
                        ? pocketFrameMaterial
                        : inventoryFrameMaterial;

                categoryFrame.enabled = visible && item != null;
            }

            if (worldParticles == null)
                return;

            if (visible)
            {
                if (!worldParticles.isPlaying)
                    worldParticles.Play();
            }
            else
            {
                worldParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
