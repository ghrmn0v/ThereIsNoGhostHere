using UnityEngine;

namespace ThereIsNoGhostHere.Player
{
    [DisallowMultipleComponent]
    public sealed class KamHouseRestriction : MonoBehaviour
    {
        [Tooltip("Use disabled BoxColliders as geometry. They must stay upright.")]
        [SerializeField] private BoxCollider[] interiorVolumes;
        [SerializeField] private Transform kamStandingArea;
        [SerializeField] private BoundaryContactEffect contactEffect;
        [SerializeField, Range(0, 1)] private float itemBounce = .30f;

        private const float BoundaryMargin = 0.01f;

        public bool ContainsInterior(Vector3 position)
        {
            foreach (BoxCollider volume in interiorVolumes)
            {
                Vector3 point = volume.transform.InverseTransformPoint(position) - volume.center;
                Vector3 half = volume.size * 0.5f;
                if (Mathf.Abs(point.x) < half.x && Mathf.Abs(point.y) <= half.y &&
                    Mathf.Abs(point.z) < half.z)
                    return true;
            }

            return false;
        }

        public Vector3 ConstrainMovement(Vector3 position, Vector3 movement, float radius)
        {
            Vector3 horizontal = new(movement.x, 0f, movement.z);
            Vector3 start = position;

            // Resolve the first contact, then sweep the residual slide along the boundary.
            for (int pass = 0; pass < 2; pass++)
            {
                float firstContact = 1f;
                Vector3 normal = Vector3.zero;
                foreach (BoxCollider volume in interiorVolumes)
                    FindContact(volume, position, horizontal, radius, ref firstContact, ref normal);

                position += horizontal * firstContact;
                if (normal == Vector3.zero)
                    break;

                Vector3 outward = -normal * Mathf.Sign(Vector3.Dot(horizontal, normal));
                contactEffect?.Report(position + Vector3.up * .85f - outward * radius, outward);
                horizontal = Vector3.ProjectOnPlane(horizontal * (1f - firstContact), normal);
            }

            Vector3 result = position - start;
            result.y = movement.y;
            return result;
        }

        private static void FindContact(BoxCollider volume, Vector3 position, Vector3 movement,
            float radius, ref float firstContact, ref Vector3 normal)
        {
            Transform frame = volume.transform;
            Vector3 point = frame.InverseTransformPoint(position) - volume.center;
            Vector3 delta = frame.InverseTransformVector(movement);
            Vector3 half = volume.size * 0.5f;
            if (Mathf.Abs(point.y) > half.y)
                return;

            Vector3 scale = frame.lossyScale;
            float marginX = (radius + BoundaryMargin) / Mathf.Abs(scale.x);
            float marginZ = (radius + BoundaryMargin) / Mathf.Abs(scale.z);
            CheckFace(point.x, delta.x, point.z, delta.z, half.x, marginX, half.z + marginZ,
                frame.right, ref firstContact, ref normal);
            CheckFace(point.z, delta.z, point.x, delta.x, half.z, marginZ, half.x + marginX,
                frame.forward, ref firstContact, ref normal);
        }

        private static void CheckFace(float position, float movement, float lateralPosition,
            float lateralMovement, float halfSize, float margin, float lateralLimit,
            Vector3 axis, ref float firstContact, ref Vector3 normal)
        {
            if (movement == 0f)
                return;

            float direction = Mathf.Sign(movement);
            if (position * direction > -halfSize)
                return;

            float face = -(halfSize + margin) * direction;
            float contact = Mathf.Max(0f, (face - position) / movement);
            if (contact >= firstContact || Mathf.Abs(lateralPosition + lateralMovement * contact) > lateralLimit)
                return;

            firstContact = contact;
            normal = axis;
        }

        public bool ContainsFootprint(Vector3 position)
        {
            if (interiorVolumes.Length == 0 || interiorVolumes[0] == null)
                return false;
            BoxCollider area = interiorVolumes[0];
            Vector3 local = area.transform.InverseTransformPoint(position) - area.center;
            return Mathf.Abs(local.x) < area.size.x * .5f && Mathf.Abs(local.z) < area.size.z * .5f;
        }

        public bool TryLimitInventoryExit(Vector3 start, Vector3 end, out Vector3 inside)
        {
            inside = end;
            if (!ContainsFootprint(start) || ContainsFootprint(end))
                return false;

            BoxCollider area = interiorVolumes[0];
            Transform frame = area.transform;
            Vector3 a = frame.InverseTransformPoint(start) - area.center;
            Vector3 b = frame.InverseTransformPoint(end) - area.center;
            Vector3 delta = b - a;
            float fraction = 1f;
            if (Mathf.Abs(b.x) >= area.size.x * .5f && delta.x != 0)
                fraction = Mathf.Min(fraction, (Mathf.Sign(delta.x) * area.size.x * .5f - a.x) / delta.x);
            if (Mathf.Abs(b.z) >= area.size.z * .5f && delta.z != 0)
                fraction = Mathf.Min(fraction, (Mathf.Sign(delta.z) * area.size.z * .5f - a.z) / delta.z);
            float marginFraction = BoundaryMargin / Mathf.Max(BoundaryMargin, Vector3.Distance(start, end));
            inside = Vector3.Lerp(start, end, Mathf.Max(0f, fraction - marginFraction));
            return true;
        }

        public bool CanReleaseInside(Vector3 center, float radius) => !ClampItem(center, radius, out _, out _);

        public void ReportItemContact(Vector3 center, float radius)
        {
            if (ClampItem(center, radius, out Vector3 nearest, out Vector3 outward))
                contactEffect?.Report(nearest + outward * radius, outward);
        }

        public void RetainThrownItem(Rigidbody body, Vector3 centerOffset, float radius)
        {
            Vector3 center = body.position + centerOffset;
            Vector3 velocity = body.linearVelocity;
            bool corrected = ClampItem(center, radius, out Vector3 correctedCenter, out Vector3 normal);
            if (corrected)
                body.position = correctedCenter - centerOffset;

            Vector3 predicted = (corrected ? correctedCenter : center) + velocity * Time.fixedDeltaTime;
            if (ClampItem(predicted, radius, out Vector3 next, out Vector3 nextNormal))
            {
                normal = nextNormal;
                Vector3 currentCenter = corrected ? correctedCenter : center;
                correctedCenter = new Vector3(Mathf.Abs(nextNormal.x) > .01f ? next.x : currentCenter.x,
                    center.y, Mathf.Abs(nextNormal.z) > .01f ? next.z : currentCenter.z);
                body.position = correctedCenter - centerOffset;
                corrected = true;
            }

            if (!corrected)
                return;

            if (Mathf.Abs(normal.x) > .01f && velocity.x * normal.x > 0)
                velocity.x *= -itemBounce;
            if (Mathf.Abs(normal.z) > .01f && velocity.z * normal.z > 0)
                velocity.z *= -itemBounce;
            body.linearVelocity = velocity;
            contactEffect?.Report(correctedCenter + normal * radius, normal);
        }

        // The first volume is the axis-aligned protected footprint.
        private bool ClampItem(Vector3 center, float radius, out Vector3 position, out Vector3 normal)
        {
            BoxCollider area = interiorVolumes[0];
            Vector3 half = Vector3.Scale(area.size, area.transform.lossyScale) * .5f;
            Vector3 origin = area.transform.TransformPoint(area.center);
            float inset = radius + BoundaryMargin;
            position = new Vector3(Mathf.Clamp(center.x, origin.x-half.x+inset, origin.x+half.x-inset),
                center.y, Mathf.Clamp(center.z, origin.z-half.z+inset, origin.z+half.z-inset));
            Vector3 difference = center-position;
            normal = difference.normalized;
            return difference.sqrMagnitude > .00000001f;
        }

        public bool TryGetRecoveryPosition(CharacterController controller, out Vector3 destination)
        {
            destination = default;
            if (kamStandingArea == null)
                return false;

            Vector3 marker = kamStandingArea.position;
            if (TryGroundPosition(controller, marker, out destination))
                return true;

            for (int ring = 1; ring <= 2; ring++)
            {
                for (int step = 0; step < 8; step++)
                {
                    float angle = step * Mathf.PI / 4f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.65f * ring);
                    if (TryGroundPosition(controller, marker + offset, out destination))
                        return true;
                }
            }

            return false;
        }

        private bool TryGroundPosition(CharacterController controller, Vector3 point, out Vector3 destination)
        {
            destination = default;
            if (!Physics.Raycast(point + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground,
                    1f, ~0, QueryTriggerInteraction.Ignore) ||
                ground.normal.y < Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad) ||
                ground.collider is CharacterController || ground.collider.attachedRigidbody != null)
                return false;

            float radius = controller.radius;
            float halfHeight = controller.height * 0.5f;
            destination = new Vector3(point.x, ground.point.y + halfHeight - controller.center.y + 0.025f, point.z);
            Vector3 center = destination + controller.transform.rotation * controller.center;
            Vector3 offset = Vector3.up * Mathf.Max(0f, halfHeight - radius);
            return !ContainsInterior(destination) &&
                !Physics.CheckCapsule(center - offset, center + offset, radius, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
