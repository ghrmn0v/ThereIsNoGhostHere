using UnityEngine;

namespace ThereIsNoGhostHere.Ghosts
{
    [CreateAssetMenu(menuName = "There Is No Ghost Here/Ghost Tuning")]
    public sealed class GhostTuning : ScriptableObject
    {
        [Min(.1f)] public float patrolSpeed = 1.4f;
        [Min(.1f)] public float pursuitSpeed = 2.65f;
        [Min(.1f)] public float huntSpeed = 3.65f;
        [Min(.1f)] public float detectionRadius = 8f;
        [Range(1f, 360f)] public float visionAngle = 120f;
        [Min(.1f)] public float proximityRadius = 1.2f;
        [Min(.1f)] public float attackDistance = .9f;
        [Min(.1f)] public float closeWarningSeconds = .75f;
        [Range(0f, 1f)] public float phaseTwoPursuitChance = .15f;
        [Min(.1f)] public float phaseTwoApproachSeconds = 3f;
        [Min(.1f)] public float phaseTwoPursuitSeconds = 5f;
        [Min(.1f)] public float warningSeconds = 2f;
        [Min(.1f)] public float chaseSeconds = 14f;
        [Min(.1f)] public float cooldownSeconds = 10f;
        [Min(.1f)] public float observationSeconds = 1.25f;
        [Min(.1f)] public float appearanceInterval = 24f;
        [Min(.1f)] public float appearanceSeconds = 1.1f;
        [Min(.1f)] public float pathInterval = .35f;
        [Min(.1f)] public float cloneAttackDistance = .8f;
        [Min(.1f)] public float cloneWarningSeconds = 1.5f;
        [Min(.1f)] public float cloneStuckSeconds = 2f;
    }
}
