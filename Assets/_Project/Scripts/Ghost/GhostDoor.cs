using ThereIsNoGhostHere.Interaction;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Ghosts
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class GhostDoor : NetworkBehaviour, IInteractable
    {
        [SerializeField] private GameObject blocker;
        [SerializeField] private BoxCollider handle;
        private readonly NetworkVariable<byte> state = new(); // open, closed, locked

        public InteractionType InteractionType => InteractionType.GeneralPress;
        public bool IsLocked => state.Value == 2;

        public override void OnNetworkSpawn()
        {
            // The scene door can outlive a Host session. Start with the same clean state as KamTasks.
            ResetRound();
            state.OnValueChanged += Changed;
            Apply();
        }

        public override void OnNetworkDespawn() => state.OnValueChanged -= Changed;
        private void Changed(byte before, byte after) => Apply();
        private void Apply() => blocker.SetActive(state.Value != 0);

        internal bool TryLock()
        {
            if (!IsServer || !IsSpawned || IsLocked || !ClearOpening()) return false;
            state.Value = 2;
            return true;
        }

        internal void ResetRound()
        {
            if (IsServer && IsSpawned) state.Value = 0;
        }

        internal void Unlock()
        {
            if (IsServer && IsSpawned && IsLocked)
                state.Value = 1;
        }

        public bool CanInteract(NetworkObject player) => IsServer && IsSpawned && !IsLocked && player != null &&
            player.TryGetComponent(out PlayerStateController status) && status.IsAlive &&
            (state.Value != 0 || ClearOpening());

        public void Interact(NetworkObject player)
        {
            if (CanInteract(player))
                state.Value = (byte)(state.Value == 0 ? 1 : 0);
        }

        private bool ClearOpening()
        {
            Vector3 size = Vector3.Scale(handle.size, handle.transform.lossyScale) * .5f;
            foreach (var hit in Physics.OverlapBox(handle.transform.TransformPoint(handle.center),
                size, handle.transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                if (hit is CharacterController || hit.attachedRigidbody != null)
                    return false;
            return true;
        }
    }
}
