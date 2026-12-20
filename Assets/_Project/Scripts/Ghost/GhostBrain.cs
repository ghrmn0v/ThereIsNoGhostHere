using System;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace ThereIsNoGhostHere.Ghosts
{
    public enum GhostState : byte
    {
        Hidden, Appearance, Patrol, Warning, Chase, ObserveEscape, Attack, Cooldown,
        Threaten, BriefPursuit, CloseWarning
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject), typeof(NavMeshAgent))]
    public sealed class GhostBrain : NetworkBehaviour
    {
        [SerializeField] private GameObject visual;
        private readonly NetworkVariable<int> phase = new(1);
        private readonly NetworkVariable<GhostState> state = new(GhostState.Hidden);
        private readonly NetworkVariable<ulong> warnedClient = new(ulong.MaxValue);
        private readonly NetworkVariable<ulong> throwWarnedClient = new(ulong.MaxValue);

        internal void SetThrowWarning(NetworkObject player)
        {
            if (IsServer) throwWarnedClient.Value = player != null ? player.OwnerClientId : ulong.MaxValue;
        }

        private GhostSession session;
        private NavMeshAgent agent;
        private NavMeshPath path;
        private NetworkObject target;
        private double stateEnds;
        private double closeAttackAt;
        private double nextPath;
        private Vector3 approachDestination;
        private int patrolIndex;
        private Vector3 lastPermittedPosition;
        private bool appearanceScheduled;

        public int Phase => phase.Value;
        public GhostState State => state.Value;
        public NetworkObject Target => IsServer ? target : null;
        public double CooldownRemaining => IsServer && State == GhostState.Cooldown
            ? Math.Max(0d, stateEnds - Now) : 0d;
        public event Action<GhostState> PresentationChanged;
        public int PlannedCloneCount => Phase == 1 ? 0 : Phase == 2 ? 1 : 2;
        public bool CanUsePatrolAbilities => Phase >= 2;
        public bool CanThrowDuringChase => IsServer && Phase == 4 && State == GhostState.Chase;

        // Phase 12 can prefilter sound emitters before applying its own hearing rules.
        public bool CanConsiderSoundSource(NetworkObject candidate) =>
            IsServer && IsSpawned && Phase >= 2 && Eligible(candidate) &&
            session.IsPermitted(candidate.transform.position);

        private double Now => NetworkManager.ServerTime.Time;
        private GhostTuning Tuning => session.Tuning;

        internal void Configure(GhostSession owner) => session = owner;

        public override void OnNetworkSpawn()
        {
            state.OnValueChanged += OnPresentationChanged;
            OnPresentationChanged(State, State);
            if (!IsServer)
                return;

            agent = GetComponent<NavMeshAgent>();
            path = new NavMeshPath();
            agent.enabled = true;
            lastPermittedPosition = transform.position;
            agent.isStopped = true;
        }

        public override void OnNetworkDespawn()
        {
            state.OnValueChanged -= OnPresentationChanged;
            if (agent != null)
                agent.enabled = false;
            target = null;
        }

        private void OnPresentationChanged(GhostState previous, GhostState current)
        {
            visual.SetActive(current != GhostState.Hidden && current != GhostState.Cooldown);
            PresentationChanged?.Invoke(current);
        }

        internal void SuspendRound()
        {
            if (!IsServer || !IsSpawned) return;
            if (agent.isOnNavMesh) agent.ResetPath();
            SetThrowWarning(null);
            warnedClient.Value = ulong.MaxValue;
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned || NetworkManager.ShutdownInProgress || !agent.isOnNavMesh ||
                !session.ClockRunning)
                return;

            if (!session.IsPermitted(transform.position))
            {
                agent.Warp(lastPermittedPosition);
                EnterCooldown();
                return;
            }
            lastPermittedPosition = transform.position;

            double now = Now;
            while (Phase < session.RequestedPhase)
            {
                phase.Value++;
                session.PublishTransition(Phase);
            }

            if (State == GhostState.Cooldown || State == GhostState.Attack)
            {
                if (now >= stateEnds)
                {
                    if (State == GhostState.Attack)
                        EnterCooldown();
                    else
                        SetState(GhostState.Patrol);
                }
                return;
            }

            if (Phase == 1)
            {
                TickAppearance(now);
                return;
            }

            agent.speed = Phase == 2 ? Tuning.patrolSpeed : Phase == 3 ? Tuning.pursuitSpeed : Tuning.huntSpeed;
            if (State == GhostState.Threaten || State == GhostState.BriefPursuit)
            {
                if (Phase == 2)
                {
                    TickPhaseTwoEncounter(now);
                    return;
                }
                target = null;
                agent.ResetPath();
                nextPath = now;
                SetState(GhostState.Patrol);
            }

            if (State == GhostState.Warning || State == GhostState.Chase || State == GhostState.ObserveEscape ||
                State == GhostState.CloseWarning)
            {
                TickHunt(now);
                return;
            }

            if (State != GhostState.Patrol)
                SetState(GhostState.Patrol);

            if (now < nextPath)
                return;
            nextPath = now + Tuning.pathInterval;

            if (FindTarget() != null)
            {
                if (Phase == 2)
                    StartPhaseTwoEncounter(now, UnityEngine.Random.value);
                else
                    StartWarning();
                return;
            }

            if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + .15f))
                Patrol();
        }

        private void TickAppearance(double now)
        {
            if (!appearanceScheduled)
            {
                appearanceScheduled = true;
                stateEnds = now + Tuning.appearanceInterval;
            }

            if (now < stateEnds)
                return;

            bool show = State == GhostState.Hidden && FindTarget() != null;
            target = null;
            SetState(show ? GhostState.Appearance : GhostState.Hidden);
            stateEnds = now + (show ? Tuning.appearanceSeconds : Tuning.appearanceInterval);
        }

        private void Patrol()
        {
            var points = session.PatrolPoints;
            for (int searched = 0; searched < points.Length; searched++)
            {
                Transform point = points[patrolIndex];
                patrolIndex = (patrolIndex + 1) % points.Length;
                if (point != null && TryPath(point.position))
                {
                    agent.isStopped = false;
                    agent.SetPath(path);
                    return;
                }
            }
        }

        private NetworkObject FindTarget()
        {
            target = null;
            float closest = Tuning.detectionRadius * Tuning.detectionRadius;
            foreach (var client in session.Manager.ConnectedClientsList)
            {
                var candidate = client.PlayerObject;
                if (!Eligible(candidate) || !session.IsPermitted(candidate.transform.position))
                    continue;
                float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                if (distance >= closest || !HasSight(candidate))
                    continue;
                if (Phase == 1 ? !TryPath(candidate.transform.position) :
                    distance > Tuning.proximityRadius * Tuning.proximityRadius && !IsFacing(candidate))
                    continue;
                closest = distance;
                target = candidate;
            }
            return target;
        }

        private void StartWarning()
        {
            warnedClient.Value = target.OwnerClientId;
            SetState(GhostState.Warning);
            FaceTarget();
            stateEnds = Now + Tuning.warningSeconds;
        }

        private void StartPhaseTwoEncounter(double now, float roll)
        {
            bool pursue = roll < Tuning.phaseTwoPursuitChance;
            approachDestination = target.transform.position;
            SetState(pursue ? GhostState.BriefPursuit : GhostState.Threaten);
            agent.ResetPath();
            FaceTarget();
            stateEnds = now + (pursue ? Tuning.phaseTwoPursuitSeconds : Tuning.phaseTwoApproachSeconds);
            nextPath = now;
            TickPhaseTwoEncounter(now);
        }

        private void TickPhaseTwoEncounter(double now)
        {
            if (now >= stateEnds || !Eligible(target) || !session.IsPermitted(target.transform.position))
            {
                EnterCooldown();
                return;
            }

            if (now < nextPath) return;
            nextPath = now + Tuning.pathInterval;
            if (!HasSight(target)) return;

            Vector3 destination = State == GhostState.Threaten ? approachDestination : target.transform.position;
            Vector3 offset = destination - transform.position;
            if (offset.sqrMagnitude <= Tuning.attackDistance * Tuning.attackDistance)
            {
                agent.ResetPath();
                FaceTarget();
            }
            else if (TryPath(destination))
            {
                agent.isStopped = false;
                agent.SetPath(path);
            }
        }

        private void TickHunt(double now)
        {
            if (State == GhostState.ObserveEscape)
            {
                if (target == null || !target.IsSpawned || now >= stateEnds)
                    EnterCooldown();
                else
                    FaceTarget();
                return;
            }

            if (!Eligible(target))
            {
                EnterCooldown();
                return;
            }

            if (!session.IsPermitted(target.transform.position))
            {
                warnedClient.Value = ulong.MaxValue;
                SetState(GhostState.ObserveEscape);
                stateEnds = now + Tuning.observationSeconds;
                FaceTarget();
                return;
            }

            if (State == GhostState.Warning)
            {
                if (now < stateEnds)
                    return;

                warnedClient.Value = ulong.MaxValue;
                SetState(GhostState.Chase);
                stateEnds = now + Tuning.chaseSeconds;
                nextPath = now;
            }

            if (now >= stateEnds)
            {
                EnterCooldown();
                return;
            }

            bool attackValid = CanCloseAttack();
            if (State == GhostState.CloseWarning)
            {
                if (!attackValid)
                {
                    warnedClient.Value = ulong.MaxValue;
                    SetState(GhostState.Chase);
                    nextPath = now;
                }
                else if (now >= closeAttackAt && target.GetComponent<PlayerStateController>().TryApplyDowningHit())
                {
                    warnedClient.Value = ulong.MaxValue;
                    SetState(GhostState.Attack);
                    stateEnds = now + .45d;
                    return;
                }
                else
                    return;
            }
            else if (attackValid)
            {
                warnedClient.Value = target.OwnerClientId;
                closeAttackAt = now + Tuning.closeWarningSeconds;
                SetState(GhostState.CloseWarning);
                return;
            }

            if (now < nextPath)
                return;
            nextPath = now + Tuning.pathInterval;
            if (TryPath(target.transform.position))
            {
                agent.isStopped = false;
                agent.SetPath(path);
            }
            else
                EnterCooldown();
        }

        private bool CanCloseAttack()
        {
            Vector3 delta = target.transform.position - transform.position;
            return Phase >= 3 && delta.sqrMagnitude <= Tuning.attackDistance * Tuning.attackDistance &&
                Mathf.Abs(delta.y) <= .75f && IsFacing(target) && HasSight(target);
        }

        private bool IsFacing(NetworkObject candidate)
        {
            Vector3 direction = candidate.transform.position - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude < .001f ||
                Vector3.Angle(transform.forward, direction) <= Tuning.visionAngle * .5f;
        }

        private bool Eligible(NetworkObject candidate) => candidate != null && candidate.IsSpawned &&
            candidate.IsPlayerObject && session.Manager.ConnectedClients.ContainsKey(candidate.OwnerClientId) &&
            candidate.GetComponent<PlayerRoleController>().IsField &&
            candidate.GetComponent<PlayerStateController>().IsAlive &&
            (!candidate.TryGetComponent(out MedkitRevival revival) || !revival.IsProtectedFromGhost);

        private bool HasSight(NetworkObject candidate)
        {
            Vector3 origin = transform.position + Vector3.up * .8f;
            Vector3 end = candidate.GetComponent<CharacterController>().bounds.center;
            return Physics.Raycast(origin, (end - origin).normalized, out RaycastHit hit,
                Vector3.Distance(origin, end) + .05f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<NetworkObject>() == candidate;
        }

        private bool TryPath(Vector3 point)
        {
            if (!session.IsPermitted(point) ||
                !NavMesh.SamplePosition(point, out NavMeshHit sample, .65f, agent.areaMask) ||
                !session.IsPermitted(sample.position) || !agent.CalculatePath(sample.position, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                return false;

            foreach (Vector3 corner in path.corners)
                if (!session.IsPermitted(corner))
                    return false;
            return true;
        }

        private void FaceTarget()
        {
            Vector3 direction = target.transform.position - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(direction);
        }

        private void EnterCooldown()
        {
            target = null;
            warnedClient.Value = ulong.MaxValue;
            SetState(GhostState.Cooldown);
            stateEnds = Now + Tuning.cooldownSeconds;
        }

        private void SetState(GhostState next)
        {
            if (state.Value == next)
                return;
            if (next != GhostState.Patrol && next != GhostState.Chase &&
                next != GhostState.Threaten && next != GhostState.BriefPursuit)
            {
                agent.isStopped = true;
                agent.ResetPath();
            }
            state.Value = next;
        }

        private void OnGUI()
        {
            if (!IsClient || !IsSpawned) return;
            ulong local = NetworkManager.LocalClientId;
            if (local == throwWarnedClient.Value)
                GUI.Box(new Rect(Screen.width * .5f - 140f, Screen.height * .20f, 280f, 36f), "An object is about to be thrown");
            if (State == GhostState.Warning && local == warnedClient.Value)
                GUI.Box(new Rect(Screen.width * .5f - 110f, Screen.height * .27f, 220f, 36f), "The ghost is close");
            if (State == GhostState.CloseWarning && local == warnedClient.Value)
                GUI.Box(new Rect(Screen.width * .5f - 110f, Screen.height * .27f, 220f, 36f), "The ghost is about to strike");
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryDebugHunt()
        {
            if (!IsServer || !IsSpawned || !session.ClockRunning || Phase < 3 ||
                State != GhostState.Patrol || FindTarget() == null)
                return false;
            StartWarning();
            return true;
        }
#endif
    }
}
