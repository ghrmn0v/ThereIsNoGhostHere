using ThereIsNoGhostHere.Ghosts;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace ThereIsNoGhostHere.Items
{
    public sealed partial class WorldItem
    {
        private NetworkObject ghostReservation;
        private GhostSession projectileSession;
        private float projectileUntil;
        private readonly NetworkVariable<bool> cloneHeld = new();
        private readonly NetworkVariable<double> flashlightDisabledUntil = new();

        internal bool GhostUseBusy => ghostReservation != null || projectileSession != null || cloneHeld.Value;
        public bool IsFlashlightDisabled => IsSpawned && NetworkManager.ServerTime.Time < flashlightDisabledUntil.Value;

        internal bool TryDisableFlashlight(double seconds)
        {
            if (!IsServer || !IsSpawned || Data.ItemId != "flashlight" || Carrier == null || IsFlashlightDisabled)
                return false;
            flashlightDisabledUntil.Value = NetworkManager.ServerTime.Time + seconds;
            return true;
        }

        internal bool TryReserveForGhost(NetworkObject owner, GhostSession session)
        {
            if (!IsServer || owner == null || !owner.IsSpawned || GhostUseBusy ||
                !CanGhostManipulate || !Data.UsesInventorySlot || !session.IsPermitted(transform.position))
                return false;
            ghostReservation = owner;
            return true;
        }

        internal void ReleaseGhostReservation(NetworkObject owner)
        {
            if (!IsServer || ghostReservation != owner) return;
            ghostReservation = null;
            cloneHeld.Value = false;
        }

        internal bool TryGhostRelocate(NetworkObject owner, GhostSession session, Vector3 point)
        {
            if (!IsServer || ghostReservation != owner || !CanGhostManipulate ||
                !TryGhostLanding(session, point, out Vector3 position))
                return false;
            SetGhostPose(position);
            body.isKinematic = false;
            retainThrownItem = true;
            retentionRadius = DropRadius;
            return true;
        }

        private float DropRadius => Vector3.Scale(pickupCollider.size, pickupCollider.transform.lossyScale).magnitude * .5f + .02f;

        private bool TryGhostLanding(GhostSession session, Vector3 point, out Vector3 position)
        {
            position = default;
            if (!session.IsPermitted(point) ||
                !NavMesh.SamplePosition(point, out NavMeshHit mesh, .45f, NavMesh.AllAreas) ||
                !session.IsPermitted(mesh.position) ||
                !Physics.Raycast(mesh.position + Vector3.up * .55f, Vector3.down, out RaycastHit support,
                    .9f, ~0, QueryTriggerInteraction.Ignore) || support.normal.y < .65f ||
                support.collider.attachedRigidbody != null || support.collider is CharacterController)
                return false;
            var half = Vector3.Scale(pickupCollider.size, pickupCollider.transform.lossyScale) * .5f;
            var center = support.point + Vector3.up * (half.magnitude + .025f);
            if (!houseRestriction.CanReleaseInside(center, DropRadius) ||
                !session.IsPermitted(center) ||
                Physics.CheckSphere(center, half.magnitude, ~0, QueryTriggerInteraction.Ignore))
                return false;
            var offset = pickupCollider.transform.TransformPoint(pickupCollider.center) - transform.position;
            position = center - offset;
            return true;
        }

        internal bool SetCloneHeld(NetworkObject owner)
        {
            if (!IsServer || ghostReservation != owner || !CanGhostManipulate || Data.IsRitualItem)
                return false;
            cloneHeld.Value = true;
            StopPhysics();
            return true;
        }

        internal void FollowClone(NetworkObject owner, Vector3 position)
        {
            if (IsServer && ghostReservation == owner && cloneHeld.Value)
                SetGhostPose(position);
        }

        internal bool TryReleaseCloneItem(NetworkObject owner, GhostSession session, Vector3 point)
        {
            if (!IsServer || ghostReservation != owner || !cloneHeld.Value ||
                !TryGhostLanding(session, point, out Vector3 position))
                return false;
            SetGhostPose(position);
            retainThrownItem = true;
            retentionRadius = DropRadius;
            ReleaseGhostReservation(owner);
            return true;
        }

        private void SetGhostPose(Vector3 position)
        {
            StopPhysics();
            body.position = position;
            networkTransform.Teleport(position, transform.rotation, transform.localScale);
        }

        internal bool TryGhostThrow(NetworkObject owner, GhostSession session, Vector3 target, float force, float seconds)
        {
            if (!IsServer || ghostReservation != owner || !CanGhostManipulate ||
                !session.IsPermitted(transform.position) || !session.IsPermitted(target))
                return false;
            var origin = pickupCollider.bounds.center;
            Vector3 direction = (target - origin).normalized;
            if (direction.sqrMagnitude < .5f) return false;

            ghostReservation = null;
            projectileSession = session;
            projectileUntil = Time.time + seconds;
            retainThrownItem = true;
            retentionRadius = DropRadius;
            SetGhostPose(transform.position);
            body.isKinematic = false;
            body.linearVelocity = direction * force + Vector3.up * .65f;
            return true;
        }

        internal void CancelGhostProjectile()
        {
            if (IsServer) projectileSession = null;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!IsServer || projectileSession == null || Time.time >= projectileUntil)
                return;
            var victim = collision.collider.GetComponentInParent<NetworkObject>();
            var session = projectileSession;
            projectileSession = null;
            if (session.CanAttackPlayer(victim))
                victim.GetComponent<ThereIsNoGhostHere.Player.PlayerStateController>().TryApplyDowningHit();
        }

        private void OnCloneHeldChanged(bool previous, bool current) => ApplyWorldPresentation();
    }
}
