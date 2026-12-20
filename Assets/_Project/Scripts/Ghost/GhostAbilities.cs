using System;
using System.Collections.Generic;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace ThereIsNoGhostHere.Ghosts
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GhostSession))]
    public sealed class GhostAbilities : MonoBehaviour
    {
        private const double DoorDisruptionInterval = 23d;
        [SerializeField] private GhostClone clonePrefab;
        [SerializeField] private Transform[] hidingPoints;
        [SerializeField] private Light[] houseLights;
        [SerializeField] private KamTasks tasks;
        [SerializeField] private GhostDoor[] doors;
        [SerializeField, Min(1f)] private float historySeconds = 30f;
        [SerializeField, Min(.1f)] private float throwWarningSeconds = 1.35f;
        [SerializeField, Min(1f)] private float throwInterval = 12f;
        [SerializeField, Min(1f)] private float throwForce = 10f;
        [SerializeField, Min(1f)] private float throwRadar = 7f;
        [SerializeField, Min(1f)] private float flashlightDisableSeconds = 15f;
        private GhostSession session;
        private readonly Dictionary<ulong, Queue<Sample>> history = new();
        private readonly List<ulong> staleHistory = new();
        private readonly List<GhostClone> clones = new();
        private double nextRecord;
        private double nextThrow;
        private double throwAt;
        private double nextWorldAction;
        private double nextStatic;
        private double nextLock;
        private WorldItem reserved;
        private NetworkObject victim;
        private NetworkObject ghostOwner;

        public IReadOnlyList<GhostClone> Clones => clones;
        public bool RadioStaticActive => tasks.GetState(KamTaskType.RemoveRadioStatic) != KamTaskState.Inactive;
        public event Action<NetworkObject> ThrowWarning;

        internal readonly struct Sample
        {
            internal readonly Vector3 Position;
            internal readonly Quaternion Rotation;
            internal readonly bool Crouched;
            internal readonly double Time;
            internal Sample(NetworkObject player, double time)
            {
                Position = player.transform.position;
                Rotation = player.transform.rotation;
                Crouched = player.GetComponent<PlayerMovement>().IsCrouching;
                Time = time;
            }
        }

        private void Awake()
        {
            session = GetComponent<GhostSession>();
            tasks.Changed += RefreshLights;
            tasks.TaskCompleted += OnTaskCompleted;
            session.Manager.OnServerStopped += OnServerStopped;
        }

        private void OnDestroy()
        {
            tasks.Changed -= RefreshLights;
            tasks.TaskCompleted -= OnTaskCompleted;
            if (session.Manager != null) session.Manager.OnServerStopped -= OnServerStopped;
        }

        private void OnServerStopped(bool wasHost)
        {
            clones.Clear();
            history.Clear();
            reserved = null;
            victim = null;
            ghostOwner = null;
            nextRecord = nextThrow = nextWorldAction = nextStatic = nextLock = 0d;
        }

        internal void SuspendRound()
        {
            if (reserved != null) reserved.ReleaseGhostReservation(ghostOwner);
            reserved = null;
            victim = null;
            foreach (var clone in clones)
                if (clone != null) clone.SuspendRound();
        }

        internal void ResetRoundContent()
        {
            SuspendRound();
            foreach (var clone in clones)
                if (clone != null && clone.IsSpawned) clone.NetworkObject.Despawn();
            foreach (var door in doors) door.ResetRound();
            OnServerStopped(false);
        }

        private void RefreshLights()
        {
            foreach (var light in houseLights)
                light.enabled = !tasks.IsPowerOut;
        }

        private void OnTaskCompleted(KamTaskType task)
        {
            if (task == KamTaskType.UnlockDoor)
                nextLock = session.Manager.ServerTime.Time + DoorDisruptionInterval;
        }

        private void Update()
        {
            if (tasks.IsSpawned && houseLights.Length > 0 && houseLights[0].enabled == tasks.IsPowerOut)
                RefreshLights();

            if (!session.Manager.IsServer || session.Manager.ShutdownInProgress || !session.ClockRunning ||
                session.ActiveGhost == null)
                return;

            GhostBrain ghost = session.ActiveGhost;
            ghostOwner = ghost.NetworkObject;
            double now = session.Manager.ServerTime.Time;
            if (now >= nextRecord)
            {
                nextRecord = now + .25d;
                Record(now);
                EnsureClones(ghost);
            }

            if (ghost.Phase < 2) return;
            if (now >= nextStatic)
            {
                nextStatic = now + UnityEngine.Random.Range(24f, 45f);
                tasks.ReportRadioInterference();
            }
            if (now >= nextLock)
            {
                nextLock = now + DoorDisruptionInterval;
                TryLockDoor(ghost.transform.position);
            }

            TickThrow(ghost, now);
            if (now >= nextWorldAction)
            {
                nextWorldAction = now + 11d;
                TryWorldAction(ghost);
            }
        }

        private void Record(double now)
        {
            staleHistory.Clear();
            foreach (ulong id in history.Keys)
                if (!session.Manager.ConnectedClients.ContainsKey(id))
                    staleHistory.Add(id);
            foreach (ulong id in staleHistory)
                history.Remove(id);

            foreach (var client in session.Manager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                // Record from Phase 1 before hunting or clone spawning begins.
                if (player == null || !player.IsSpawned || !player.GetComponent<PlayerRoleController>().IsField ||
                    !player.GetComponent<PlayerStateController>().IsAlive || !session.IsPermitted(player.transform.position))
                    continue;
                if (!history.TryGetValue(client.ClientId, out var ring))
                {
                    ring = new Queue<Sample>();
                    history.Add(client.ClientId, ring);
                }
                while (ring.Count > 0 && (now - ring.Peek().Time > historySeconds || ring.Count >= 240))
                    ring.Dequeue();
                ring.Enqueue(new Sample(player, now));
            }
        }

        internal Queue<Sample> HistoryFor(NetworkObject source) =>
            source != null && history.TryGetValue(source.OwnerClientId, out var ring) ? ring : null;

        internal NetworkObject ChooseSource(GhostClone clone)
        {
            var candidates = new List<NetworkObject>();
            foreach (var client in session.Manager.ConnectedClientsList)
                if (session.CanAttackPlayer(client.PlayerObject) && HistoryFor(client.PlayerObject)?.Count >= 2)
                    candidates.Add(client.PlayerObject);
            if (candidates.Count == 0) return null;
            candidates.Sort((a,b) => a.OwnerClientId.CompareTo(b.OwnerClientId));
            return candidates[clones.IndexOf(clone) % candidates.Count];
        }

        private void EnsureClones(GhostBrain ghost)
        {
            clones.RemoveAll(c => c == null || !c.IsSpawned);
            if (clonePrefab == null || clones.Count >= ghost.PlannedCloneCount) return;
            for (int i = clones.Count; i < ghost.PlannedCloneCount; i++)
            {
                var point = session.PatrolPoints[(i * 3 + 1) % session.PatrolPoints.Length].position;
                if (!NavMesh.SamplePosition(point, out NavMeshHit hit, .4f, NavMesh.AllAreas) ||
                    !session.IsPermitted(hit.position))
                    break;
                var clone = Instantiate(clonePrefab, hit.position, Quaternion.identity);
                clone.Configure(session, this);
                clones.Add(clone);
                clone.NetworkObject.Spawn(destroyWithScene: true);
            }
        }

        private bool TryLockDoor(Vector3? at)
        {
            foreach (var door in doors)
                if (door != null && (!at.HasValue || (at.Value - door.transform.position).sqrMagnitude < 64f) &&
                    tasks.TryLockDoor(door))
                    return true;
            return false;
        }

#if UNITY_EDITOR
        public bool TryDebugLockDoor() => TryLockDoor(null);
#endif

        internal WorldItem FindItem(Vector3 at, float radius, bool decoysOnly)
        {
            WorldItem best = null;
            float nearest = radius * radius;
            foreach (var obj in session.Manager.SpawnManager.SpawnedObjectsList)
            {
                if (!obj.TryGetComponent(out WorldItem item) || !item.CanGhostManipulate ||
                    item.GhostUseBusy || !item.Data.UsesInventorySlot ||
                    (decoysOnly && item.Data.IsRitualItem) || !session.IsPermitted(item.transform.position))
                    continue;
                float distance = (item.transform.position - at).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                best = item;
            }
            return best;
        }

        private NetworkObject NearbyTarget(Vector3 at)
        {
            NetworkObject best = null;
            float nearest = throwRadar * throwRadar;
            foreach (var client in session.Manager.ConnectedClientsList)
            {
                var candidate = client.PlayerObject;
                if (!session.CanAttackPlayer(candidate)) continue;
                float distance = (candidate.transform.position - at).sqrMagnitude;
                if (distance >= nearest || !ClearToPlayer(at + Vector3.up * .8f, candidate)) continue;
                best = candidate;
                nearest = distance;
            }
            return best;
        }

        private static bool ClearToPlayer(Vector3 at, NetworkObject player)
        {
            Vector3 delta = player.GetComponent<CharacterController>().bounds.center - at;
            return Physics.Raycast(at, delta.normalized, out RaycastHit hit, delta.magnitude + .07f,
                ~0, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<NetworkObject>() == player;
        }

        private void TickThrow(GhostBrain ghost, double now)
        {
            bool permitted = ghost.Phase == 2 || ghost.CanThrowDuringChase;
            if (reserved != null)
            {
                if (!permitted || !session.CanAttackPlayer(victim) || now >= throwAt)
                {
                    if (permitted && session.CanAttackPlayer(victim) && now >= throwAt &&
                        ClearToPlayer(reserved.transform.position, victim))
                        reserved.TryGhostThrow(ghostOwner, session, victim.GetComponent<CharacterController>().bounds.center,
                            throwForce, 2.5f);
                    reserved.ReleaseGhostReservation(ghostOwner);
                    reserved = null;
                    victim = null;
                    ghost.SetThrowWarning(null);
                }
                return;
            }

            if (!permitted || now < nextThrow) return;
            nextThrow = now + throwInterval;
            var candidate = ghost.Phase == 2 ? NearbyTarget(ghost.transform.position) : ghost.Target;
            var item = FindItem(ghost.transform.position, throwRadar, decoysOnly: false);
            if (!session.CanAttackPlayer(candidate) || item == null || !ClearToPlayer(item.transform.position, candidate) ||
                !item.TryReserveForGhost(ghostOwner, session)) return;
            reserved = item;
            victim = candidate;
            throwAt = now + throwWarningSeconds;
            ghost.SetThrowWarning(victim);
            ThrowWarning?.Invoke(victim);
        }

        private void TryWorldAction(GhostBrain ghost)
        {
            var player = NearbyTarget(ghost.transform.position);
            if (player != null)
            {
                player.GetComponent<PlayerItemStorage>().GetPocketItem(1)?.TryDisableFlashlight(flashlightDisableSeconds);
                return;
            }

            var item = FindItem(ghost.transform.position, 4f, decoysOnly: false);
            if (item == null || hidingPoints.Length == 0 || !item.TryReserveForGhost(ghostOwner, session)) return;
            int start = UnityEngine.Random.Range(0, hidingPoints.Length);
            for (int i = 0; i < hidingPoints.Length; i++)
                if (item.TryGhostRelocate(ghostOwner, session, hidingPoints[(start + i) % hidingPoints.Length].position))
                    break;
            item.ReleaseGhostReservation(ghostOwner);
        }
    }
}
