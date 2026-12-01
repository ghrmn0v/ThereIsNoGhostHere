
using Unity.Netcode;

namespace ThereIsNoGhostHere.Interaction
{
    public interface IInteractable
    {
        InteractionType InteractionType { get; }

        bool CanInteract(NetworkObject interactor);

        void Interact(NetworkObject interactor);
    }
}
