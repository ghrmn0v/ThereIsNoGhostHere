using System.Collections.Generic;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Networking;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace ThereIsNoGhostHere.Ghosts
{
    [RequireComponent(typeof(NetworkObject), typeof(NavMeshAgent))]
    public sealed class GhostClone : NetworkBehaviour
    {
        [SerializeField] private Renderer body;
        private readonly NetworkVariable<Color> color = new(Color.gray);
        private readonly NetworkVariable<bool> crouched = new();
        private readonly NetworkVariable<ulong> warnedClient = new(ulong.MaxValue);
        private GhostSession session;
        private GhostAbilities owner;
        private NetworkObject source;
        private NavMeshAgent agent;
        private NavMeshPath path;
        private double playedThrough;
        private float nextStep;
        private float nextAttack;
        private float attackAt;
        private float nextCarry;
        private float lastProgressAt;
        private readonly List<(Vector3 position, float retryAt)> failedDestinations = new();
        private Vector3 progressPosition;
        private Vector3 destination;
        private Vector3? blockedReplayDestination;
        private bool movingToDestination;
        private bool recovering;
        private NetworkObject attackTarget;
        private WorldItem held;
        private Vector3 pickupPosition;
        private MaterialPropertyBlock tint;

        internal void Configure(GhostSession session, GhostAbilities owner)
        {
            this.session = session;
            this.owner = owner;
        }

        public override void OnNetworkSpawn()
        {
            color.OnValueChanged += OnColorChanged;
            ApplyColor();
            if (!IsServer) return;
            agent = GetComponent<NavMeshAgent>();
            path = new NavMeshPath();
            agent.enabled = true;
            RecordProgress();
        }

        public override void OnNetworkPreDespawn()
        {
            if (IsServer && !NetworkManager.ShutdownInProgress)
                Drop();
            base.OnNetworkPreDespawn();
        }

        public override void OnNetworkDespawn()
        {
            color.OnValueChanged -= OnColorChanged;
            if (agent != null) agent.enabled = false;
        }

        private void OnColorChanged(Color previous, Color current) => ApplyColor();

        private void ApplyColor()
        {
            tint ??= new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color.Value);
            tint.SetColor("_Color", color.Value);
            body.SetPropertyBlock(tint);
        }

        internal void SuspendRound()
        {
            if (!IsServer || !IsSpawned) return;
            if (agent.isOnNavMesh) agent.ResetPath();
            CancelAttack();
            Drop();
        }

        private void Update()
        {
            float height = crouched.Value ? 1f : 1.8f;
            body.transform.localScale = new Vector3(.65f, height * .5f, .65f);
            body.transform.localPosition = Vector3.up * (height * .5f);
            if (!IsServer || !IsSpawned || NetworkManager.ShutdownInProgress || !session.ClockRunning || !agent.isOnNavMesh)
                return;

            if (Time.time < nextStep) return;
            nextStep = Time.time + .12f;

            if (UpdateNavigation())
                return;

            if (!session.CanAttackPlayer(source))
            {
                Drop();
                NetworkObject replacement = owner.ChooseSource(this);
                if (source != replacement)
                {
                    source = replacement;
                    playedThrough = 0;
                    agent.ResetPath();
                    movingToDestination = false;
                    blockedReplayDestination = null;
                    if (source != null)
                    {
                        var appearance = source.GetComponent<PlayerVisualController>().BodyRenderer;
                        color.Value = appearance != null ? appearance.material.color : Color.gray;
                    }
                }
            }

            if (source == null)
            {
                if (warnedClient.Value != ulong.MaxValue) CancelAttack();
                return;
            }

            if (held != null)
            {
                if (Time.time >= nextCarry)
                    Drop();
                if (held != null)
                    held.FollowClone(NetworkObject, transform.position + Vector3.up * .7f + transform.forward * .38f);
            }
            else if (Time.time >= nextCarry)
            {
                nextCarry = Time.time + 8f;
                WorldItem item = owner.FindItem(transform.position, 1.15f, decoysOnly: true);
                if (item != null && item.TryReserveForGhost(NetworkObject, session))
                {
                    pickupPosition = item.transform.position;
                    if (item.SetCloneHeld(NetworkObject))
                        held = item;
                    else
                        item.ReleaseGhostReservation(NetworkObject);
                }
            }

            TickAttack();
            if (movingToDestination)
                return;

            Queue<GhostAbilities.Sample> history = owner.HistoryFor(source);
            if (history == null) return;
            foreach (var sample in history)
            {
                if (sample.Time <= playedThrough) continue;
                playedThrough = sample.Time;
                if (IsFailedDestination(sample.Position)) continue;
                if (!TryPath(sample.Position, out Vector3 point))
                {
                    blockedReplayDestination ??= sample.Position;
                    continue;
                }
                if (IsFailedDestination(point)) continue;

                blockedReplayDestination = null;
                crouched.Value = sample.Crouched;
                agent.speed = sample.Crouched ? 1.5f : 2.8f;
                if ((point - transform.position).sqrMagnitude < .12f)
                    transform.rotation = sample.Rotation;
                else if (agent.SetPath(path))
                {
                    destination = point;
                    movingToDestination = true;
                    RecordProgress();
                }
                return;
            }
        }

        private bool UpdateNavigation()
        {
            if ((transform.position - progressPosition).sqrMagnitude >= .04f)
                RecordProgress();

            if (movingToDestination && !agent.pathPending &&
                (destination - transform.position).sqrMagnitude <= .1225f)
            {
                movingToDestination = recovering = false;
                agent.ResetPath();
            }

            if (Time.time - lastProgressAt >= session.Tuning.cloneStuckSeconds &&
                (movingToDestination || blockedReplayDestination.HasValue || IsPassage(transform.position)))
            {
                Recover();
                return true;
            }
            return recovering;
        }

        private void Recover()
        {
            failedDestinations.RemoveAll(failed => failed.retryAt <= Time.time);
            Vector3 failedPoint = movingToDestination ? destination : blockedReplayDestination ?? transform.position;
            failedDestinations.Add((failedPoint, Time.time + 8f));
            blockedReplayDestination = null;
            movingToDestination = recovering = false;
            agent.ResetPath();
            RecordProgress();
            CancelAttack();
            Drop();

            for (int i = 0; i < 8; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 45f, 0f) * -transform.forward * 2f;
                if (TryRecoverTo(transform.position + offset)) return;
            }
            foreach (Transform point in session.PatrolPoints)
                if (point != null && TryRecoverTo(point.position)) return;
        }

        private bool TryRecoverTo(Vector3 point)
        {
            if (IsFailedDestination(point) || !TryPath(point, out Vector3 candidate) ||
                IsFailedDestination(candidate) || IsPassage(candidate) ||
                (candidate - transform.position).sqrMagnitude < 1f || !agent.SetPath(path))
                return false;

            destination = candidate;
            movingToDestination = recovering = true;
            return true;
        }

        private bool IsFailedDestination(Vector3 point)
        {
            foreach (var failed in failedDestinations)
                if (Time.time < failed.retryAt && (point - failed.position).sqrMagnitude < .64f) return true;
            return false;
        }

        private bool IsPassage(Vector3 point)
        {
            if (!NavMesh.FindClosestEdge(point, out NavMeshHit edge, agent.areaMask) || edge.distance < .55f)
                return true;

            return RisesOrFalls(point, Vector3.right) || RisesOrFalls(point, Vector3.left) ||
                RisesOrFalls(point, Vector3.forward) || RisesOrFalls(point, Vector3.back);
        }

        private bool RisesOrFalls(Vector3 point, Vector3 direction) =>
            NavMesh.SamplePosition(point + direction * .65f, out NavMeshHit sample, .45f, agent.areaMask) &&
            Mathf.Abs(sample.position.y - point.y) > .18f &&
            !NavMesh.Raycast(point, sample.position, out _, agent.areaMask);

        private void RecordProgress()
        {
            progressPosition = transform.position;
            lastProgressAt = Time.time;
        }

        private bool TryPath(Vector3 point, out Vector3 destinationOnMesh)
        {
            destinationOnMesh = default;
            if (!session.IsPermitted(point) ||
                !NavMesh.SamplePosition(point, out NavMeshHit hit, .45f, agent.areaMask) ||
                !session.IsPermitted(hit.position) || !agent.CalculatePath(hit.position, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                return false;

            foreach (Vector3 corner in path.corners)
                if (!session.IsPermitted(corner)) return false;

            destinationOnMesh = hit.position;
            return true;
        }

        private void Drop()
        {
            if (held == null) return;
            for (int i = 0; i < 8; i++)
            {
                Vector3 position = transform.position + Quaternion.Euler(0, i * 45f, 0) * Vector3.forward * .75f;
                if (held.TryReleaseCloneItem(NetworkObject, session, position))
                {
                    held = null;
                    return;
                }
            }
            if (held.TryReleaseCloneItem(NetworkObject, session, pickupPosition))
                held = null;
        }

        private void TickAttack()
        {
            if (warnedClient.Value != ulong.MaxValue)
            {
                if (!CanAttack(attackTarget))
                    CancelAttack();
                else if (Time.time >= attackAt)
                {
                    if (attackTarget.GetComponent<PlayerStateController>().TryApplyDowningHit())
                        nextAttack = Time.time + 10f;
                    CancelAttack();
                }
                return;
            }

            if (Time.time < nextAttack) return;
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                var victim = client.PlayerObject;
                if (!CanAttack(victim)) continue;
                attackTarget = victim;
                warnedClient.Value = victim.OwnerClientId;
                attackAt = Time.time + session.Tuning.cloneWarningSeconds;
                return;
            }
        }

        private bool CanAttack(NetworkObject victim)
        {
            if (!session.IsPermitted(transform.position) || !session.CanAttackPlayer(victim) ||
                (victim.transform.position - transform.position).sqrMagnitude >
                    session.Tuning.cloneAttackDistance * session.Tuning.cloneAttackDistance)
                return false;

            Vector3 from = transform.position + Vector3.up * .75f;
            Vector3 delta = victim.GetComponent<CharacterController>().bounds.center - from;
            return Physics.Raycast(from, delta.normalized, out RaycastHit hit, delta.magnitude + .05f,
                ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<NetworkObject>() == victim;
        }

        private void CancelAttack()
        {
            attackTarget = null;
            warnedClient.Value = ulong.MaxValue;
        }

        private void OnGUI()
        {
            if (IsClient && IsSpawned && warnedClient.Value == NetworkManager.LocalClientId)
                GUI.Box(new Rect(Screen.width * .5f - 130f, Screen.height * .34f, 260f, 36f),
                    "Something is about to attack");
        }
    }
}
