using ThereIsNoGhostHere.Interaction;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;
using GameInteractionType = ThereIsNoGhostHere.Interaction.InteractionType;

namespace ThereIsNoGhostHere.Kam
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class KamTaskStation : NetworkBehaviour, IInteractable
    {
        [SerializeField] private KamTaskType task = KamTaskType.RestoreLights;
        [SerializeField] private Transform standingArea;
        [SerializeField, Range(.1f, 2.5f)] private float interactionDistance = 2.5f;

        public KamTaskType Task => task;
        public GameInteractionType InteractionType => GameInteractionType.GeneralPress;

        public bool IsInRange(NetworkObject player) =>
            IsSpawned && isActiveAndEnabled && standingArea != null && player != null &&
            player.TryGetComponent(out PlayerInteractor interactor) &&
            interactor.IsWithinInteractionRange(transform.position, interactionDistance);

        public bool CanInteract(NetworkObject player) =>
            IsServer && player != null && player.TryGetComponent(out BookReadingSession session) &&
            session.CanStartPanelTask(this);

        public void Interact(NetworkObject player)
        {
            if (CanInteract(player))
                player.GetComponent<BookReadingSession>().TryStartPanelTask(this);
        }
    }
}
