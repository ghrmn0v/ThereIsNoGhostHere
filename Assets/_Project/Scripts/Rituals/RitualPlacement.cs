using System.Collections.Generic;
using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    public static class RitualPlacement
    {
        public static bool TryFind(Transform[] anchors, Transform excluded, System.Random random,
            out Transform selected, out Vector3 position, out Quaternion orientation)
        {
            var choices = new List<Transform>(anchors);
            while (choices.Count > 0)
            {
                int index = random.Next(choices.Count);
                Transform anchor = choices[index];
                choices.RemoveAt(index);
                if (anchor == null || anchor == excluded)
                    continue;

                int first = random.Next(8);
                for (int offset = 0; offset < 8; offset++)
                {
                    Quaternion rotation = Quaternion.Euler(0, (first + offset) * 45f, 0);
                    if (!HasClearance(anchor.position, rotation))
                        continue;

                    selected = anchor;
                    position = anchor.position;
                    orientation = rotation;
                    return true;
                }
            }

            selected = null;
            position = default;
            orientation = default;
            return false;
        }

        private static bool HasClearance(Vector3 position, Quaternion rotation)
        {
            if (Physics.CheckBox(position + Vector3.up * .65f, new Vector3(1.55f,.56f,.93f),
                    rotation, ~0, QueryTriggerInteraction.Ignore))
                return false;

            // Sample the ring, each helper, the left action space, and the crossing lane.
            for (int side = -3; side <= 3; side++)
            {
                for (int depth = -1; depth <= 1; depth++)
                {
                    Vector3 point = position + rotation * new Vector3(side * .50f, 0, depth * .73f);
                    if (!Physics.Raycast(point + Vector3.up * .16f, Vector3.down, out RaycastHit ground,
                            .22f, ~0, QueryTriggerInteraction.Ignore) ||
                        ground.normal.y < .98f || ground.collider.attachedRigidbody != null)
                        return false;
                }
            }

            return true;
        }
    }
}

