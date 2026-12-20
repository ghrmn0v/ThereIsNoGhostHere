using System;
using System.Collections.Generic;
using ThereIsNoGhostHere.Ghosts;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace ThereIsNoGhostHere.Networking
{
    public enum PreparationStage : byte
    {
        WaitingForPlayers,
        RoleSelection,
        Countdown,
        Preparing,
        AwaitingFirstEntry,
        ActiveRound,
        Victory,
        Defeat,
        Resetting,
        Cancelled
    }

    public struct LobbyParticipant : INetworkSerializable, IEquatable<LobbyParticipant>
    {
        public ulong ClientId;
        public PlayerRole Preference;
        public PlayerRole Role;
        public int Station;

        public bool Equals(LobbyParticipant other) => ClientId == other.ClientId &&
            Preference == other.Preference && Role == other.Role && Station == other.Station;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Preference);
            serializer.SerializeValue(ref Role);
            serializer.SerializeValue(ref Station);
        }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class RoundPreparation : NetworkBehaviour
    {
        public const int Capacity = 4;
        public const double CountdownSeconds = 10d;
        public const ulong NoLeader = ulong.MaxValue;

        [SerializeField] private NetworkManager manager;
        [SerializeField] private ItemSpawnManager items;
        [SerializeField] private GhostSession ghost;
        [SerializeField] private KamHouseRestriction house;
        [SerializeField] private BoxCollider houseFloor;
        [SerializeField] private Transform[] spawnPositions;
        private readonly NetworkVariable<PreparationStage> stage = new();
        private readonly NetworkVariable<ulong> roundId = new();
        private readonly NetworkVariable<ulong> leader = new(NoLeader);
        private readonly NetworkVariable<double> deadline = new();
        private readonly NetworkVariable<bool> firstEntry = new();
        private readonly NetworkVariable<int> minimumPlayers = new(Capacity);
        private readonly Dictionary<ulong, int> seats = new();
        private NetworkList<LobbyParticipant> participants;
        private ulong sequence;
        private double earliestPreparation;
        private bool gameplayCursorReleased;

        public static RoundPreparation Current { get; private set; }
        public static bool GameplayBlocked => Current != null &&
            (Current.IsSpawned || Current.manager.IsListening) && Current.Stage != PreparationStage.AwaitingFirstEntry && Current.Stage != PreparationStage.ActiveRound;
        internal static ulong GameplayRequestRoundId => Current != null && Current.IsSpawned ? Current.RoundId : 0;
        internal static bool IsCurrentGameplayRequest(ulong id) => !GameplayBlocked && id == GameplayRequestRoundId;
        public PreparationStage Stage => stage.Value;
        public ulong RoundId => roundId.Value;
        public ulong Leader => leader.Value;
        public int MinimumPlayers => minimumPlayers.Value;
        public int ParticipantCount => participants.Count;
        public bool HasFirstEntry => firstEntry.Value;
        public double SecondsRemaining => IsSpawned && Stage == PreparationStage.Countdown
            ? Math.Max(0d, IsServer ? earliestPreparation - Time.realtimeSinceStartupAsDouble :
                deadline.Value - manager.ServerTime.Time) : 0d;

        // Phase 10B may start its authoritative clock from this server-only event.
        public event Action<ulong, NetworkObject> FirstHouseEntry;
        public LobbyParticipant ParticipantAt(int index) => participants[index];

        private void Awake()
        {
            participants = new NetworkList<LobbyParticipant>();
            Current = this;
            FirstHouseEntry += StartRound;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
            manager.OnClientConnectedCallback += OnConnected;
            manager.OnClientDisconnectCallback += OnDisconnected;
            manager.OnServerStopped += OnServerStopped;
        }

        public override void OnDestroy()
        {
            FirstHouseEntry -= StartRound;
            if (Current == this) Current = null;
            if (manager != null)
            {
                manager.ConnectionApprovalCallback = null;
                manager.OnClientConnectedCallback -= OnConnected;
                manager.OnClientDisconnectCallback -= OnDisconnected;
                manager.OnServerStopped -= OnServerStopped;
            }
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            gameplayCursorReleased = false;
            if (!IsServer) return;
            participants.Clear();
            stage.Value = PreparationStage.WaitingForPlayers;
            minimumPlayers.Value = Capacity;
            leader.Value = NoLeader;
            deadline.Value = 0d;
            ClearRoundClock();
            roundId.Value = ++sequence;
            foreach (var client in manager.ConnectedClientsList)
                OnConnected(client.ClientId);
        }

        private void OnServerStopped(bool wasHost) => seats.Clear();

        private void Approve(NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            bool accepting = !IsSpawned || Stage == PreparationStage.WaitingForPlayers ||
                Stage == PreparationStage.RoleSelection;
            int station = FindOpenStation();
            response.Approved = accepting && seats.Count < Capacity && station >= 0;
            response.CreatePlayerObject = response.Approved;
            if (!response.Approved)
            {
                response.Reason = accepting ? "The lobby is full." : "The round has already started.";
                return;
            }

            seats.Add(request.ClientNetworkId, station);
            response.Position = spawnPositions[station].position;
            response.Rotation = spawnPositions[station].rotation;
        }

        private int FindOpenStation()
        {
            for (int i = 0; i < spawnPositions.Length; i++)
            {
                if (!seats.ContainsValue(i)) return i;
            }
            return -1;
        }

        private void OnConnected(ulong id)
        {
            if (!IsServer || !IsSpawned || IndexOf(id) >= 0 ||
                !manager.ConnectedClients.TryGetValue(id, out var client) || client.PlayerObject == null)
                return;

            if (!seats.TryGetValue(id, out int station)) return;
            if (Stage != PreparationStage.WaitingForPlayers && Stage != PreparationStage.RoleSelection)
            {
                manager.DisconnectClient(id, "The round has already started.");
                return;
            }
            participants.Add(new LobbyParticipant { ClientId = id, Station = station });
            PlacePlayer(client.PlayerObject, station);
            SetLeader();
        }

        private void OnDisconnected(ulong id)
        {
            seats.Remove(id);
            if (!IsServer || !IsSpawned || manager.ShutdownInProgress || id == NetworkManager.ServerClientId) return;
            int index = IndexOf(id);
            if (index < 0) return;
            if (Stage == PreparationStage.ActiveRound)
            {
                // The design counts a disconnected Field as dead. Record it from the assigned
                // roster because Netcode despawns the player before the disconnect callback.
                if (participants[index].Role == PlayerRole.Field)
                    deadFields.Add(id);
                else if (participants[index].Role == PlayerRole.Kam)
                    CancelForKamDeparture();
                SetLeader(id);
                return;
            }
            if (HasOutcome || Stage == PreparationStage.Cancelled || Stage == PreparationStage.Resetting)
            {
                SetLeader(id);
                return;
            }
            if (Stage == PreparationStage.Preparing || Stage == PreparationStage.AwaitingFirstEntry)
            {
                // The round has not started. Return through the normal content and roster reset.
                stage.Value = PreparationStage.Resetting;
                return;
            }
            participants.RemoveAt(index);
            if (Stage == PreparationStage.RoleSelection || Stage == PreparationStage.Countdown)
                CancelPreparation();
            SetLeader();
        }

        private void SetLeader(ulong excluded = NoLeader)
        {
            leader.Value = NoLeader;
            for (int i = 0; i < participants.Count; i++)
                if (participants[i].ClientId != excluded && TryGetPlayer(participants[i].ClientId, out _))
                    leader.Value = Math.Min(Leader, participants[i].ClientId);
        }

        private int IndexOf(ulong id)
        {
            for (int i = 0; i < participants.Count; i++)
                if (participants[i].ClientId == id) return i;
            return -1;
        }

        private void CancelPreparation()
        {
            stage.Value = PreparationStage.WaitingForPlayers;
            deadline.Value = 0d;
            roundId.Value = ++sequence;
            for (int i = 0; i < participants.Count; i++)
            {
                LobbyParticipant participant = participants[i];
                participant.Role = PlayerRole.Unassigned;
                participant.Preference = PlayerRole.Unassigned;
                participants[i] = participant;
                if (TryGetPlayer(participant.ClientId, out var player))
                    player.GetComponent<PlayerRoleController>().TrySetRole(PlayerRole.Unassigned);
            }
        }

        public void RequestStart() => StartRpc(RoundId);
        public void RequestRole(PlayerRole preference) => RoleRpc(RoundId, preference);
        public void RequestFinalize() => FinalizeRpc(RoundId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void StartRpc(ulong id, RpcParams rpc = default)
        {
            if (Stage == PreparationStage.WaitingForPlayers && CanLead(rpc.Receive.SenderClientId, id))
                stage.Value = PreparationStage.RoleSelection;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void RoleRpc(ulong id, PlayerRole preference, RpcParams rpc = default) =>
            SetPreference(rpc.Receive.SenderClientId, id, preference);

        private bool SetPreference(ulong sender, ulong id, PlayerRole preference)
        {
            if (!IsServer || !IsSpawned || manager.ShutdownInProgress || id != RoundId ||
                Stage != PreparationStage.RoleSelection ||
                (preference != PlayerRole.Kam && preference != PlayerRole.Field)) return false;
            int index = IndexOf(sender);
            if (index < 0) return false;
            var participant = participants[index];
            participant.Preference = preference;
            participants[index] = participant;
            return true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void FinalizeRpc(ulong id, RpcParams rpc = default)
        {
            if (CanLead(rpc.Receive.SenderClientId, id))
                FinalizeRoles();
        }

        private bool CanLead(ulong sender, ulong id) => IsServer && IsSpawned &&
            !manager.ShutdownInProgress && id == RoundId && sender == Leader &&
            IndexOf(sender) >= 0 && ParticipantCount >= MinimumPlayers && seats.Count == ParticipantCount;

        private bool FinalizeRoles()
        {
            if (Stage != PreparationStage.RoleSelection || !RosterReady()) return false;
            int kam = SelectKam(participants);

            for (int i = 0; i < participants.Count; i++)
            {
                var participant = participants[i];
                participant.Role = i == kam ? PlayerRole.Kam : PlayerRole.Field;
                participants[i] = participant;
                TryGetPlayer(participant.ClientId, out var player);
                player.GetComponent<PlayerRoleController>().TrySetRole(participant.Role);
            }
            earliestPreparation = Time.realtimeSinceStartupAsDouble + CountdownSeconds;
            deadline.Value = manager.ServerTime.Time + CountdownSeconds;
            stage.Value = PreparationStage.Countdown;
            return true;
        }

        private static int SelectKam(NetworkList<LobbyParticipant> roster)
        {
            var candidates = new List<int>(Capacity);
            for (int i = 0; i < roster.Count; i++)
                if (roster[i].Preference == PlayerRole.Kam) candidates.Add(i);
            return candidates.Count == 0 ? UnityEngine.Random.Range(0, roster.Count) :
                candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }

        private bool RosterReady()
        {
            if (ParticipantCount < MinimumPlayers || ParticipantCount > Capacity) return false;
            for (int i = 0; i < participants.Count; i++)
                if (!TryGetPlayer(participants[i].ClientId, out _)) return false;
            return true;
        }

        private bool TryGetPlayer(ulong id, out NetworkObject player)
        {
            player = manager.ConnectedClients.TryGetValue(id, out var client) ? client.PlayerObject : null;
            return player != null && player.IsSpawned && player.IsPlayerObject;
        }

        private void Update()
        {
            if (!IsSpawned || manager.ShutdownInProgress) return;
            if (IsClient && !GameplayBlocked && !gameplayCursorReleased)
            {
                gameplayCursorReleased = true;
                manager.LocalClient?.PlayerObject?.GetComponent<PlayerLook>()?.SetModalCursor(false);
            }
            if (!IsServer) return;
            if (Stage == PreparationStage.Countdown && SecondsRemaining <= 0)
                Prepare();
            if (Stage == PreparationStage.AwaitingFirstEntry && !HasFirstEntry)
                ObserveFirstEntry();
            if (Stage == PreparationStage.Cancelled && CancellationSecondsRemaining <= 0)
                stage.Value = PreparationStage.Resetting;
            if (Stage == PreparationStage.Resetting) ResetForLobby();
            TickRound();
        }

        private void Prepare()
        {
            if (!RosterReady())
            {
                CancelPreparation();
                return;
            }

            stage.Value = PreparationStage.Preparing;
            for (int i = 0; i < participants.Count; i++)
            {
                var participant = participants[i];
                TryGetPlayer(participant.ClientId, out var player);
                player.GetComponent<PlayerStateController>().ResetForPreparation();
                player.GetComponent<PlayerMovement>().ClearModalMovementInput();
                PlacePlayer(player, participant.Station);
            }

            Physics.SyncTransforms();
            items.SpawnInitialItems();
            ghost.SpawnGhost();
            if (Stage != PreparationStage.Preparing) return;
            if (!items.IsRoundContentReady || ghost.ActiveGhost == null)
            {
                Debug.LogError("[RoundPreparation] Content initialization failed. End the session before retrying.");
                return;
            }
            deadline.Value = 0d;
            stage.Value = PreparationStage.AwaitingFirstEntry;
        }

        private void PlacePlayer(NetworkObject player, int station)
        {
            Transform spawn = spawnPositions[station];
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.GetComponent<NetworkTransform>().Teleport(spawn.position, spawn.rotation, player.transform.localScale);
            controller.enabled = true;
        }

        private void ObserveFirstEntry()
        {
            for (int i = 0; i < participants.Count; i++)
            {
                if (!TryGetPlayer(participants[i].ClientId, out var player) ||
                    !player.GetComponent<PlayerStateController>().IsAlive ||
                    !player.GetComponent<PlayerRoleController>().IsField ||
                    !IsInsideHouse(player.transform.position)) continue;
                firstEntry.Value = true;
                FirstHouseEntry?.Invoke(RoundId, player);
                return;
            }
        }

        private bool IsInsideHouse(Vector3 position)
        {
            if (!house.ContainsInterior(position)) return false;
            Vector3 local = houseFloor.transform.InverseTransformPoint(position) - houseFloor.center;
            Vector3 half = houseFloor.size * .5f;
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.z) < half.z;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryAllowReducedParty(int count)
        {
            if (!IsServer || !IsSpawned || Stage != PreparationStage.WaitingForPlayers ||
                count < 1 || count > Capacity) return false;
            minimumPlayers.Value = count;
            return true;
        }
#endif
    }
}
