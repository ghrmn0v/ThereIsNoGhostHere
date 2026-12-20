using System;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Player;
using ThereIsNoGhostHere.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace ThereIsNoGhostHere.Ghosts
{
    [DisallowMultipleComponent]
    public sealed class GhostSession : MonoBehaviour
    {
        public const double RoundLimitSeconds = 1200d;
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private ItemSpawnManager rituals;
        [SerializeField] private KamTasks kamTasks;
        [SerializeField] private KamHouseRestriction house;
        [SerializeField] private BoxCollider[] safeZones;
        [SerializeField] private GhostBrain ghostPrefab;
        [SerializeField] private GhostTuning tuning;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float maxWalkableY = 4.5f;

        private GhostBrain ghost;

        public GhostBrain ActiveGhost => ghost != null && ghost.IsSpawned ? ghost : null;
        public event Action<int> PhaseTransition;
        internal NetworkManager Manager => networkManager;
        internal Transform[] PatrolPoints => patrolPoints;
        internal GhostTuning Tuning => tuning;
        internal bool ClockRunning => RoundPreparation.Current != null && RoundPreparation.Current.ClockRunning;
        internal double Elapsed => RoundPreparation.Current != null ? RoundPreparation.Current.Elapsed : 0d;
        internal int RequestedPhase => Elapsed >= 900d && rituals.CompletedRitualCount > 0 ? 4 :
            Elapsed >= 600d ? 3 : Elapsed >= 300d ? 2 : 1;

        private void Awake()
        {
            if (FindFirstObjectByType<ThereIsNoGhostHere.Networking.RoundPreparation>() == null)
                networkManager.OnServerStarted += SpawnGhost;
            networkManager.OnServerStopped += ResetSession;
        }

        private void OnDestroy()
        {
            if (networkManager == null) return;
            networkManager.OnServerStarted -= SpawnGhost;
            networkManager.OnServerStopped -= ResetSession;
        }

        private void ResetSession(bool wasHost)
        {
            ghost = null;
        }

        internal void SpawnGhost()
        {
            if (!networkManager.IsServer || networkManager.ShutdownInProgress || ActiveGhost != null)
                return;

            if (!NavMesh.SamplePosition(spawnPoint.position, out NavMeshHit hit, .45f, NavMesh.AllAreas) ||
                !IsPermitted(hit.position))
            {
                Debug.LogError("[Ghost] Spawn anchor has no permitted NavMesh.", this);
                return;
            }

            ghost = Instantiate(ghostPrefab, hit.position, spawnPoint.rotation);
            ghost.Configure(this);
            ghost.NetworkObject.Spawn(destroyWithScene: true);
        }

        internal void SuspendRound()
        {
            ActiveGhost?.SuspendRound();
            GetComponent<GhostAbilities>().SuspendRound();
            foreach (var item in FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
                item.CancelGhostProjectile();
        }

        internal void ResetRoundContent()
        {
            GetComponent<GhostAbilities>().ResetRoundContent();
            if (ActiveGhost != null) ActiveGhost.NetworkObject.Despawn();
            ghost = null;
        }

        internal bool IsPermitted(Vector3 position)
        {
            if (!house.ContainsInterior(position) || position.y > maxWalkableY)
                return false;

            foreach (BoxCollider zone in safeZones)
            {
                Vector3 local = zone.transform.InverseTransformPoint(position) - zone.center;
                if (Mathf.Abs(local.x) <= zone.size.x * .5f && Mathf.Abs(local.z) <= zone.size.z * .5f)
                    return false;
            }
            return true;
        }

        public bool CanAttackPlayer(NetworkObject player) => networkManager.IsServer && ClockRunning && ActiveGhost != null &&
            ActiveGhost.Phase >= 2 && player != null && player.IsSpawned && player.IsPlayerObject &&
            networkManager.ConnectedClients.ContainsKey(player.OwnerClientId) && IsPermitted(player.transform.position) &&
            player.GetComponent<PlayerRoleController>().IsField && player.GetComponent<PlayerStateController>().IsAlive &&
            !player.GetComponent<MedkitRevival>().IsProtectedFromGhost;

        internal void PublishTransition(int phase)
        {
            kamTasks.ReportPowerOutage();
            PhaseTransition?.Invoke(phase);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryDebugSetElapsed(double seconds) =>
            ClockRunning && seconds <= RoundLimitSeconds &&
            RoundPreparation.Current.TryDebugAdvanceRound(seconds - Elapsed);
#endif
    }
}
