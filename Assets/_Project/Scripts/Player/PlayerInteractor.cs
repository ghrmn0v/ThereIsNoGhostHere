
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Rituals;
using UnityEngine;
using Unity.Netcode;
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Interaction;
using ThereIsNoGhostHere.Networking;
using GameInteractionType = ThereIsNoGhostHere.Interaction.InteractionType;

namespace ThereIsNoGhostHere.Player
{
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(PlayerInputReader))]
    [RequireComponent(typeof(PlayerLook))]
    public class PlayerInteractor : NetworkBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraTransform;

        [Header("Interaction Settings")]
        [SerializeField, Min(0.1f)]
        private float interactionDistance = 2.5f;

        [SerializeField]
        private LayerMask raycastMask = ~0;

        [Header("Server Validation")]
        [SerializeField, Min(0.01f)]
        private float requestCooldown = 0.15f;

        [Header("Debug")]
        [SerializeField] private bool drawDebugRay = false;
        [SerializeField] private bool logServerValidation = true;

        private PlayerInputReader _input;
        private PlayerLook _look;
        private BookReadingSession _bookReading;
        private PlayerStateController _state;
        private MedkitRevival _revival;

        private IInteractable _currentTarget;
        private MonoBehaviour _currentTargetComponent;

        private float _nextLocalRequestTime;
        private float _nextServerRequestTime;

        public IInteractable CurrentTarget =>
            _currentTargetComponent != null
                ? _currentTarget
                : null;

        public bool HasTarget => CurrentTarget != null;

        public float InteractionDistance =>
            interactionDistance;

        private void Awake()
        {
            _input = GetComponent<PlayerInputReader>();
            _look = GetComponent<PlayerLook>();
            _bookReading = GetComponent<BookReadingSession>();
            _state = GetComponent<PlayerStateController>();
            _revival = GetComponent<MedkitRevival>();
        }

        public override void OnNetworkSpawn()
        {
            _nextLocalRequestTime = 0f;
            _nextServerRequestTime = 0f;

            ClearTarget();
        }

        private void LateUpdate()
        {
            if (ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked || !IsSpawned || !IsOwner)
            {
                ClearTarget();
                return;
            }

            if (_state == null || !_state.IsAlive || !_input.GameplayInputEnabled ||
                cameraTransform == null)
            {
                ClearTarget();
                return;
            }

            UpdateTarget();
            HandleInteractionInput();
        }

        // LOCAL TARGET DETECTION

        private void UpdateTarget()
        {
            Vector3 origin = cameraTransform.position;
            Vector3 direction = cameraTransform.forward;

            if (!TryGetFirstHit(
                origin,
                direction,
                out RaycastHit hit))
            {
                ClearTarget();

                DrawRay(
                    origin,
                    direction,
                    interactionDistance,
                    Color.red
                );

                return;
            }

            IInteractable interactable =
                hit.collider.GetComponentInParent<IInteractable>();

            if (interactable is MonoBehaviour component &&
                component.isActiveAndEnabled)
            {
                _currentTarget = interactable;
                _currentTargetComponent = component;

                DrawRay(
                    origin,
                    direction,
                    hit.distance,
                    Color.green
                );

                return;
            }

            ClearTarget();

            DrawRay(
                origin,
                direction,
                hit.distance,
                Color.yellow
            );
        }

        // LOCAL INPUT

        private void HandleInteractionInput()
        {
            if (!HasTarget)
                return;

            GameInteractionType interaction = _currentTarget is RitualSlot && _input.GeneralInteractPressed &&
                GetComponent<ThereIsNoGhostHere.Items.PlayerItemStorage>().InventoryItem?.IsSacred != true
                ? GameInteractionType.GeneralPress : _currentTarget.InteractionType;
            bool pressed = interaction switch
            {
                GameInteractionType.Press => _input.InteractPressed,
                GameInteractionType.GeneralPress => _input.GeneralInteractPressed,
                _ => false
            };
            if (!pressed)
                return;

            if (Time.unscaledTime < _nextLocalRequestTime)
                return;

            NetworkObject targetObject =
                _currentTargetComponent
                    .GetComponentInParent<NetworkObject>();

            if (targetObject == null ||
                !targetObject.IsSpawned)
            {
                return;
            }

            _nextLocalRequestTime =
                Time.unscaledTime + requestCooldown;

            NetworkObjectReference targetReference =
                new NetworkObjectReference(targetObject);

            RequestInteractRpc(
                RoundPreparation.GameplayRequestRoundId,
                targetReference,
                _look.Pitch,
                interaction,
                GetComponent<ThereIsNoGhostHere.Items.PlayerItemStorage>().SelectedPocketIndex
            );
        }

        // SERVER RPC

        [Rpc(
            SendTo.Server,
            Delivery = RpcDelivery.Reliable,
            InvokePermission = RpcInvokePermission.Owner
        )]
        private void RequestInteractRpc(
            ulong roundId,
            NetworkObjectReference targetReference,
            float requestedPitch,
            GameInteractionType requestedInteraction,
            int selectedPocket,
            RpcParams rpcParams = default)
        {
            if (!RoundPreparation.IsCurrentGameplayRequest(roundId) ||
                !IsServer || !IsSpawned || _state == null || !_state.IsAlive || NetworkManager.ShutdownInProgress ||
                (_bookReading != null && _bookReading.IsModalActive) || (_revival != null && _revival.IsReviving))
                return;

            ulong senderId =
                rpcParams.Receive.SenderClientId;

            // 1. Ownership validation.

            if (senderId != OwnerClientId)
            {
                LogRejected("Invalid sender.");
                return;
            }

            // 2. Request frequency validation.

            if (Time.unscaledTime < _nextServerRequestTime)
                return;

            _nextServerRequestTime =
                Time.unscaledTime + requestCooldown;

            // 3. Pitch validation.

            if (!IsFinite(requestedPitch))
            {
                LogRejected("Invalid pitch.");
                return;
            }

            if (Mathf.Abs(requestedPitch) > _look.MaxPitch)
            {
                LogRejected("Pitch out of range.");
                return;
            }

            // 4. Network target validation.

            if (!targetReference.TryGet(
                out NetworkObject targetObject,
                NetworkManager))
            {
                LogRejected("Target not found.");
                return;
            }

            if (targetObject == null ||
                !targetObject.IsSpawned)
            {
                LogRejected("Target is not spawned.");
                return;
            }

            if (targetObject == NetworkObject)
            {
                LogRejected("Self interaction.");
                return;
            }

            if (cameraTransform == null)
            {
                LogRejected("Missing camera reference.");
                return;
            }

            // 5. Reconstruct the ray using server position,
            // server yaw and validated client pitch.

            Vector3 serverOrigin =
                cameraTransform.position;

            Quaternion serverLookRotation =
                transform.rotation *
                Quaternion.Euler(
                    requestedPitch,
                    0f,
                    0f
                );

            Vector3 serverDirection =
                serverLookRotation * Vector3.forward;

            // 6. Distance and line-of-sight validation.

            if (!TryGetFirstHit(
                serverOrigin,
                serverDirection,
                out RaycastHit serverHit))
            {
                LogRejected("Target out of reach or aim.");
                return;
            }

            IInteractable interactable =
                serverHit.collider
                    .GetComponentInParent<IInteractable>();

            if (!(interactable is MonoBehaviour component) ||
                !component.isActiveAndEnabled)
            {
                LogRejected("Obstacle or invalid target.");
                return;
            }

            NetworkObject hitObject =
                component.GetComponentInParent<NetworkObject>();

            if (hitObject != targetObject)
            {
                LogRejected("Target mismatch.");
                return;
            }

            // 7. Interaction type validation.

            if (requestedInteraction == GameInteractionType.GeneralPress && interactable is RitualSlot ritualSlot)
            {
                ritualSlot.Circle.TryIgnite(NetworkObject, selectedPocket);
                return;
            }

            if (interactable.InteractionType != requestedInteraction ||
                (requestedInteraction != GameInteractionType.Press &&
                 requestedInteraction != GameInteractionType.GeneralPress))
            {
                LogRejected("Unsupported interaction type.");
                return;
            }

            // 8. Object-specific validation.

            if (!interactable.CanInteract(NetworkObject))
            {
                LogRejected("CanInteract returned false.");
                return;
            }

            // 9. Execute interaction on the server only.

            if (logServerValidation)
            {
                Debug.Log(
                    $"[INTERACTION][SERVER] ACCEPTED | " +
                    $"Client: {senderId} | " +
                    $"Target: {targetObject.name}",
                    this
                );
            }

            interactable.Interact(NetworkObject);
        }

        // SHARED RAYCAST

        public bool IsWithinInteractionRange(Vector3 point, float maxDistance)
        {
            float distance = Mathf.Min(interactionDistance, maxDistance);
            return cameraTransform != null && (cameraTransform.position - point).sqrMagnitude <= distance * distance;
        }

        internal bool HasInteractionLineOfSight(NetworkObject target, Vector3 point)
        {
            if (!IsWithinInteractionRange(point, interactionDistance))
                return false;

            Vector3 origin = cameraTransform.position;
            Vector3 direction = (point - origin).normalized;
            return TryGetFirstHit(origin, direction, out RaycastHit hit) &&
                hit.collider.GetComponentInParent<NetworkObject>() == target;
        }

        private bool TryGetFirstHit(
            Vector3 origin,
            Vector3 direction,
            out RaycastHit firstHit)
        {
            RaycastHit[] hits = Physics.RaycastAll(
                origin,
                direction,
                interactionDistance,
                raycastMask,
                QueryTriggerInteraction.Collide
            );

            System.Array.Sort(
                hits,
                (a, b) => a.distance.CompareTo(b.distance)
            );

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform))
                    continue;

                if (hit.collider.isTrigger &&
                    !hit.collider.GetComponentInParent<ThereIsNoGhostHere.Ghosts.GhostDoor>() &&
                    (!hit.collider.TryGetComponent(out RitualSlot slot) || !slot.IsVisibleTo(NetworkObject)))
                    continue;

                if (hit.collider.TryGetComponent(out BookStation book) && !book.IsVisibleTo(NetworkObject))
                    continue;

                firstHit = hit;
                return true;
            }

            firstHit = default;
            return false;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) &&
                   !float.IsInfinity(value);
        }

        private void ClearTarget()
        {
            _currentTarget = null;
            _currentTargetComponent = null;
        }

        private void LogRejected(string reason)
        {
            if (!logServerValidation)
                return;

            Debug.Log(
                $"[INTERACTION][SERVER] REJECTED | " +
                $"Client: {OwnerClientId} | " +
                $"Reason: {reason}",
                this
            );
        }

        private void DrawRay(
            Vector3 origin,
            Vector3 direction,
            float distance,
            Color color)
        {
            if (!drawDebugRay)
                return;

            Debug.DrawRay(
                origin,
                direction * distance,
                color
            );
        }

        public override void OnNetworkDespawn()
        {
            ClearTarget();

            _nextLocalRequestTime = 0f;
            _nextServerRequestTime = 0f;

            base.OnNetworkDespawn();
        }
    }
}
