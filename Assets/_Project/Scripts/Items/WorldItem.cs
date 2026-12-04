
using ThereIsNoGhostHere.Interaction;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using GameInteractionType = ThereIsNoGhostHere.Interaction.InteractionType;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject), typeof(Rigidbody), typeof(NetworkTransform))]
    [RequireComponent(typeof(NetworkRigidbody))]
    public sealed class WorldItem : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ItemData itemData;
        [SerializeField] private Renderer worldRenderer;
        [SerializeField] private BoxCollider pickupCollider;

        [Header("Throw Settings")]
        [SerializeField, Min(0f)] private float throwSpeed = 5f;
        [SerializeField, Min(0f)] private float upwardBoost = 1f;

        private ItemWorldVisual worldVisual;
        private Rigidbody body;
        private NetworkTransform networkTransform;

        private Vector3 originalSpawnPosition;
        private Quaternion originalSpawnRotation;
        private bool hasOriginalSpawnTransform;

        private static readonly NetworkObjectReference NoCarrier =
            new((NetworkObject)null);

        private readonly NetworkVariable<NetworkObjectReference> carrier = new(
            NoCarrier,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public ItemData Data => itemData;

        public GameInteractionType InteractionType =>
            GameInteractionType.Press;

        public bool IsCarried =>
            !carrier.Value.Equals(NoCarrier);

        public bool IsInWorld =>
            IsSpawned && !IsCarried;

        public NetworkObject Carrier =>
            IsSpawned && IsCarried &&
            carrier.Value.TryGet(out var player, NetworkManager)
                ? player
                : null;

        private void Awake()
        {
            worldVisual = GetComponent<ItemWorldVisual>();
            body = GetComponent<Rigidbody>();
            networkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (IsServer)
            {
                if (!hasOriginalSpawnTransform)
                {
                    originalSpawnPosition = transform.position;
                    originalSpawnRotation = transform.rotation;
                    hasOriginalSpawnTransform = true;
                }
                else
                {
                    StopPhysics();

                    body.position = originalSpawnPosition;
                    body.rotation = originalSpawnRotation;

                    transform.SetPositionAndRotation(
                        originalSpawnPosition,
                        originalSpawnRotation);

                    carrier.Value = NoCarrier;
                }
            }

            carrier.OnValueChanged += OnCarrierChanged;

            ApplyWorldPresentation();
        }

        public override void OnNetworkDespawn()
        {
            carrier.OnValueChanged -= OnCarrierChanged;

            StopPhysics();

            base.OnNetworkDespawn();
        }

        public bool CanInteract(NetworkObject interactor)
        {
            return interactor != null &&
                   interactor.TryGetComponent<PlayerItemStorage>(
                       out var storage) &&
                   storage.CanStore(this);
        }

        public void Interact(NetworkObject interactor)
        {
            if (IsServer &&
                interactor != null &&
                interactor.TryGetComponent<PlayerItemStorage>(
                    out var storage))
            {
                storage.TryPickUp(this);
            }
        }

        internal bool TrySetCarrier(NetworkObject player)
        {
            if (!IsServer ||
                !IsInWorld ||
                player == null ||
                !player.IsSpawned)
            {
                return false;
            }

            carrier.Value = new NetworkObjectReference(player);

            return true;
        }

        internal bool TryThrow(
            NetworkObject player,
            Vector3 origin,
            Vector3 direction,
            float releaseDistance)
        {
            if (!CanRelease(player) ||
                pickupCollider == null ||
                !player.IsSpawned)
            {
                return false;
            }

            direction = direction.normalized;

            if (direction.sqrMagnitude < 0.01f)
                return false;

            float radius = Vector3.Scale(
                pickupCollider.size,
                pickupCollider.transform.lossyScale
            ).magnitude * 0.5f + 0.02f;

            // First try the normal forward release.
            bool foundPosition = TryFindReleasePosition(
                player,
                origin,
                direction,
                releaseDistance,
                radius,
                out Vector3 releasePosition);

            // If a wall blocks the forward release,
            // try the player's right side.
            if (!foundPosition)
            {
                foundPosition = TryFindReleasePosition(
                    player,
                    origin,
                    player.transform.right,
                    releaseDistance,
                    radius,
                    out releasePosition);
            }

            // If the right side is blocked, try the left.
            if (!foundPosition)
            {
                foundPosition = TryFindReleasePosition(
                    player,
                    origin,
                    -player.transform.right,
                    releaseDistance,
                    radius,
                    out releasePosition);
            }

            // Keep the item if no safe position exists.
            if (!foundPosition)
                return false;

            Quaternion rotation =
                Quaternion.LookRotation(direction);

            Vector3 localCenter = transform.InverseTransformPoint(
                pickupCollider.transform.TransformPoint(
                    pickupCollider.center));

            Vector3 centerOffset = rotation * Vector3.Scale(
                localCenter,
                transform.lossyScale);

            Vector3 velocity =
                direction * throwSpeed +
                Vector3.up * upwardBoost;

            Release(
                releasePosition - centerOffset,
                rotation,
                velocity);

            return true;
        }

        private bool TryFindReleasePosition(
            NetworkObject player,
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            float radius,
            out Vector3 releasePosition)
        {
            releasePosition = Vector3.zero;

            direction = direction.normalized;

            // Check whether the starting point overlaps
            // solid geometry other than the player.
            foreach (var hit in Physics.OverlapSphere(
                origin,
                radius,
                ~0,
                QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(player.transform))
                    return false;
            }

            float availableDistance = maxDistance;

            // Find the nearest obstacle along the release path.
            foreach (var hit in Physics.SphereCastAll(
                origin,
                radius,
                direction,
                maxDistance,
                ~0,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(player.transform))
                    continue;

                availableDistance = Mathf.Min(
                    availableDistance,
                    hit.distance - 0.03f);
            }

            // Try progressively closer release positions.
            for (float distance = availableDistance;
                 distance >= 0.05f;
                 distance -= 0.05f)
            {
                Vector3 candidate =
                    origin + direction * distance;

                // The final position must also be clear
                // of the player's own collider.
                if (Physics.CheckSphere(
                    candidate,
                    radius,
                    ~0,
                    QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                releasePosition = candidate;
                return true;
            }

            return false;
        }

        internal bool TryDropNear(NetworkObject player, Vector3 feet)
        {
            if (!CanRelease(player) || !player.IsSpawned || NetworkManager.ShutdownInProgress ||
                OwnerClientId != Unity.Netcode.NetworkManager.ServerClientId || pickupCollider == null)
                return false;

            Vector3 halfSize = Vector3.Scale(pickupCollider.size, pickupCollider.transform.lossyScale) * 0.5f;
            Vector3 localCenter = Quaternion.Inverse(transform.rotation) *
                (pickupCollider.transform.TransformPoint(pickupCollider.center) - transform.position);
            Quaternion localBoxRotation = Quaternion.Inverse(transform.rotation) * pickupCollider.transform.rotation;
            Quaternion dropRotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            Quaternion boxRotation = dropRotation * localBoxRotation;
            Vector3 centerOffset = dropRotation * localCenter;

            // Three rings keep the search bounded and leave room for multiple released items.
            for (int ring = 0; ring < 3; ring++)
            {
                float radius = 0.65f + ring * 0.4f;
                for (int step = 0; step < 8; step++)
                {
                    float angle = (step + ring * 0.5f) * Mathf.PI / 4f;
                    Vector3 offset = dropRotation *
                        new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                    if (!TryFindDropCenter(feet, offset, halfSize, boxRotation, out Vector3 center))
                        continue;

                    Release(center - centerOffset, dropRotation, Vector3.zero);
                    return true;
                }
            }

            if (!hasOriginalSpawnTransform)
                return false;

            Vector3 originalCenter = originalSpawnPosition + originalSpawnRotation * localCenter;
            Quaternion originalBoxRotation = originalSpawnRotation * localBoxRotation;
            // Lift the clearance check slightly to allow the existing floor contact.
            if (Physics.CheckBox(originalCenter + Vector3.up * 0.012f, halfSize, originalBoxRotation,
                    ~0, QueryTriggerInteraction.Ignore))
                return false;

            Debug.LogWarning($"[ItemDrop] No nearby placement for {name}. Restoring its original spawn.", this);
            RecoverToSpawn(player);
            return true;
        }

        private static bool TryFindDropCenter(Vector3 feet, Vector3 offset, Vector3 halfSize,
            Quaternion boxRotation, out Vector3 center)
        {
            center = default;
            const float groundTolerance = 0.7f;
            const float clearance = 0.025f;
            Vector3 aboveCandidate = feet + offset + Vector3.up * groundTolerance;
            if (!Physics.Raycast(aboveCandidate, Vector3.down, out RaycastHit ground,
                    groundTolerance * 2f, ~0, QueryTriggerInteraction.Ignore) ||
                ground.normal.y < 0.65f || ground.collider.attachedRigidbody != null ||
                ground.collider is CharacterController)
                return false;

            // Keep drops on this side of walls and let the full box settle above slopes.
            if (Physics.Linecast(feet + Vector3.up * 0.55f, ground.point + Vector3.up * 0.55f,
                    ~0, QueryTriggerInteraction.Ignore))
                return false;

            float verticalExtent =
                Mathf.Abs((boxRotation * Vector3.right).y) * halfSize.x +
                Mathf.Abs((boxRotation * Vector3.up).y) * halfSize.y +
                Mathf.Abs((boxRotation * Vector3.forward).y) * halfSize.z;
            const float castHeight = 0.45f;
            Vector3 aboveGround = ground.point + Vector3.up * (verticalExtent + castHeight);
            if (Physics.CheckBox(aboveGround, halfSize, boxRotation, ~0, QueryTriggerInteraction.Ignore) ||
                !Physics.BoxCast(aboveGround, halfSize, Vector3.down, out RaycastHit support, boxRotation,
                    castHeight + clearance, ~0, QueryTriggerInteraction.Ignore) ||
                support.collider != ground.collider || support.normal.y < 0.65f)
                return false;

            center = aboveGround + Vector3.down * (support.distance - clearance);
            return !Physics.CheckBox(center, halfSize, boxRotation, ~0, QueryTriggerInteraction.Ignore);
        }

        internal void RecoverToSpawn(NetworkObject player)
        {
            if (hasOriginalSpawnTransform && CanRelease(player))
            {
                Release(
                    originalSpawnPosition,
                    originalSpawnRotation,
                    Vector3.zero);
            }
        }

        private bool CanRelease(NetworkObject player)
        {
            return IsServer &&
                   IsSpawned &&
                   IsCarried &&
                   networkTransform.CanCommitToTransform &&
                   player != null &&
                   carrier.Value.NetworkObjectId ==
                   player.NetworkObjectId;
        }

        private void Release(
            Vector3 position,
            Quaternion rotation,
            Vector3 velocity)
        {
            StopPhysics();

            body.position = position;
            body.rotation = rotation;

            networkTransform.Teleport(
                position,
                rotation,
                transform.localScale);

            carrier.Value = NoCarrier;

            body.linearVelocity = velocity;
        }

        private void OnCarrierChanged(
            NetworkObjectReference previous,
            NetworkObjectReference next)
        {
            ApplyWorldPresentation();
        }

        private void ApplyWorldPresentation()
        {
            bool visible = !IsCarried;
            if (worldVisual != null)
                worldVisual.SetWorldVisible(itemData, visible);

            if (worldRenderer != null)
                worldRenderer.enabled = visible;

            if (pickupCollider != null)
                pickupCollider.enabled = visible;

            if (!IsServer || !visible)
                StopPhysics();
            else
                body.isKinematic = false;
        }

        private void StopPhysics()
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
        }
    }
}
