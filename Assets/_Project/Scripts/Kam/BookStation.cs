using ThereIsNoGhostHere.Interaction;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;
using GameInteractionType = ThereIsNoGhostHere.Interaction.InteractionType;

namespace ThereIsNoGhostHere.Kam
{
    [RequireComponent(typeof(NetworkObject), typeof(BoxCollider))]
    public sealed class BookStation : NetworkBehaviour, IInteractable
    {
        [SerializeField] private Renderer bookRenderer;
        [SerializeField, Range(0.1f, 2.5f)] private float interactionDistance = 2.5f;

        public GameInteractionType InteractionType => GameInteractionType.GeneralPress;

        private void Awake()
        {
            SetLocalVisible(false);
        }

        public bool IsVisibleTo(NetworkObject player) =>
            player != null && player.IsSpawned && player.IsPlayerObject &&
            player.TryGetComponent(out PlayerRoleController role) && role.IsKam;

        public void SetLocalVisible(bool visible)
        {
            if (bookRenderer != null)
                bookRenderer.enabled = visible;
        }

        public bool IsWithinReadingRange(NetworkObject player) =>
            player != null && player.TryGetComponent(out PlayerInteractor interactor) &&
            interactor.IsWithinInteractionRange(transform.position, interactionDistance);

        public bool CanInteract(NetworkObject interactor) =>
            IsServer && IsSpawned && isActiveAndEnabled && IsVisibleTo(interactor) &&
            IsWithinReadingRange(interactor) &&
            interactor.TryGetComponent(out PlayerStateController state) && state.IsAlive &&
            interactor.TryGetComponent(out BookReadingSession session) && !session.IsModalActive;

        public void Interact(NetworkObject interactor)
        {
            if (CanInteract(interactor))
                interactor.GetComponent<BookReadingSession>().BeginReading(this);
        }

        public void IgnorePlayerCollision(CharacterController controller)
        {
            Physics.IgnoreCollision(GetComponent<BoxCollider>(), controller);
        }
    }
}
