using System;
using System.Collections.Generic;
using ThereIsNoGhostHere.Ghosts;
using ThereIsNoGhostHere.Networking;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Kam
{
    public enum AstralAbility : byte { None, GhostLocation, CloneVerification, Debug }

    public struct AstralMarker : INetworkSerializable, IEquatable<AstralMarker>
    {
        public Vector3 Position;
        public byte Kind;
        public bool Equals(AstralMarker other) => Position.Equals(other.Position) && Kind == other.Kind;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Kind);
        }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(BookReadingSession))]
    public sealed class AstralSession : NetworkBehaviour
    {
        [SerializeField, Range(1f, 30f)] private float duration = 30f;
        [SerializeField, Range(3f, 5f)] private float detectionSeconds = 4f;
        [SerializeField] private bool reactDuringCloneVerification;
        private readonly NetworkVariable<double> expiresAt = new(0d, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<double> scareUntil = new(0d, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<AstralAbility> ability = new(AstralAbility.None, NetworkVariableReadPermission.Owner);
        private readonly NetworkVariable<int> floor = new(0, NetworkVariableReadPermission.Owner);
        private NetworkList<AstralMarker> markers;

        private BookReadingSession book;
        private AstralView view;
        private GhostSession ghostSession;
        private bool wasActive;
        private double detectAt;
        private double nextProjection;
        private readonly List<AstralMarker> projection = new();

        public bool IsAstralActive => IsSpawned && book.IsAstralModal;
        public double RemainingDuration => IsAstralActive
            ? Math.Max(0d, expiresAt.Value - NetworkManager.ServerTime.Time) : 0d;
        public bool CanTransmitVoice => !IsAstralActive;
        public AstralAbility Ability => ability.Value;
        public int CurrentFloor => floor.Value;
        internal int MarkerCount => markers.Count;
        internal AstralMarker MarkerAt(int index) => markers[index];

        public event Action<bool> AstralStateChanged;
        public event Action EnteredAstral;
        public event Action ExitedAstral;
        public event Action DetectedByGhost;

        private void Awake()
        {
            book = GetComponent<BookReadingSession>();
            markers = new NetworkList<AstralMarker>(null, NetworkVariableReadPermission.Owner);
        }

        protected override void OnNetworkPostSpawn()
        {
            book.ModalChanged += OnModalChanged;
            if (IsServer)
                ghostSession = FindFirstObjectByType<GhostSession>();
            if (IsOwner)
            {
                view = FindFirstObjectByType<AstralView>();
                if (view != null)
                    view.SetSession(this);
            }

            OnModalChanged();
        }

        public override void OnNetworkDespawn()
        {
            book.ModalChanged -= OnModalChanged;
            if (view != null)
                view.SetSession(null);
            SetActive(false);
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsServer || !IsAstralActive || NetworkManager.ShutdownInProgress)
                return;
            double now = NetworkManager.ServerTime.Time;
            if (now >= expiresAt.Value)
            {
                ForceExit();
                return;
            }
            var ghost = ghostSession != null ? ghostSession.ActiveGhost : null;
            bool exposed = ghost != null && FloorOf(ghost.transform.position) == CurrentFloor &&
                (Ability == AstralAbility.GhostLocation || (Ability == AstralAbility.CloneVerification && reactDuringCloneVerification));
            if (!exposed)
                detectAt = 0d;
            else if (detectAt == 0d)
                detectAt = now + detectionSeconds;
            else if (now >= detectAt)
            {
                scareUntil.Value = now + 1.2d;
                ForceExit();
                DetectedByGhost?.Invoke();
                return;
            }

            if (now >= nextProjection)
            {
                nextProjection = now + .2d;
                Project(ghost);
            }
        }

        private static int FloorOf(Vector3 position) => position.y >= 2.95f ? 1 : 0;

        private void Project(GhostBrain ghost)
        {
            projection.Clear();
            if (Ability == AstralAbility.GhostLocation && ghost != null)
                AddMarker(ghost.transform.position, 0);
            if (Ability == AstralAbility.CloneVerification)
            {
                foreach (var client in NetworkManager.ConnectedClientsList)
                {
                    var p = client.PlayerObject;
                    if (p != null && p.IsSpawned && p.GetComponent<PlayerRoleController>().IsField &&
                        !p.GetComponent<PlayerStateController>().IsDead &&
                        ghostSession != null && ghostSession.IsPermitted(p.transform.position))
                        AddMarker(p.transform.position, 1);
                }

                var ghostAbilities = ghostSession == null ? null : ghostSession.GetComponent<GhostAbilities>();
                if (ghostAbilities != null)
                    foreach (var clone in ghostAbilities.Clones)
                        if (clone != null && clone.IsSpawned)
                            AddMarker(clone.transform.position, 2);
            }

            if (projection.Count == markers.Count)
            {
                bool unchanged = true;
                for (int i = 0; i < projection.Count; i++)
                    unchanged &= projection[i].Equals(markers[i]);
                if (unchanged) return;
            }
            markers.Clear();
            foreach (var marker in projection) markers.Add(marker);
        }

        private void AddMarker(Vector3 position, byte kind)
        {
            if (FloorOf(position) == CurrentFloor)
                projection.Add(new AstralMarker { Position = position, Kind = kind });
        }

        public void RequestEntry() => RequestAbility(AstralAbility.GhostLocation, 0);

        public void RequestAbility(AstralAbility requested, int selectedFloor)
        {
            if (IsSpawned && IsOwner && !IsAstralActive)
                RequestEntryRpc(RoundPreparation.GameplayRequestRoundId, requested, selectedFloor);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestEntryRpc(ulong roundId, AstralAbility requested, int selectedFloor, RpcParams rpcParams = default)
        {
            if (RoundPreparation.IsCurrentGameplayRequest(roundId) && rpcParams.Receive.SenderClientId == OwnerClientId)
                TryActivate(requested, selectedFloor);
        }

        public bool TryActivate(AstralAbility requested, int selectedFloor)
        {
            if (!CanEnter() || selectedFloor < 0 || selectedFloor > 1 ||
                (requested != AstralAbility.GhostLocation && requested != AstralAbility.CloneVerification) ||
                ghostSession == null || ghostSession.ActiveGhost == null)
                return false;
            int charge = requested == AstralAbility.GhostLocation ? 5 : 10;
            if (!book.Tasks.TrySpendPoints(charge))
                return false;

            Enter(requested, selectedFloor);
            return true;
        }

        private bool CanEnter() => IsServer && IsSpawned && !NetworkManager.ShutdownInProgress &&
            !IsAstralActive && book.CanBeginAstral;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryEnterFromBook()
        {
            if (!CanEnter()) return false;
            Enter(AstralAbility.Debug, 0);
            return true;
        }
#endif

        private void Enter(AstralAbility requested, int selectedFloor)
        {
            detectAt = nextProjection = 0d;
            floor.Value = selectedFloor;
            ability.Value = requested;
            expiresAt.Value = NetworkManager.ServerTime.Time + Mathf.Clamp(duration, 1f, 30f);
            book.BeginAstral();
        }

        public void RequestFloor(int requested)
        {
            if (IsOwner && IsAstralActive)
                FloorRpc(RoundPreparation.GameplayRequestRoundId, requested);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void FloorRpc(ulong roundId, int requested, RpcParams rpcParams = default)
        {
            if (!IsServer || !IsAstralActive || !RoundPreparation.IsCurrentGameplayRequest(roundId) ||
                NetworkManager.ShutdownInProgress || rpcParams.Receive.SenderClientId != OwnerClientId ||
                Ability == AstralAbility.CloneVerification || requested < 0 || requested > 1 || requested == floor.Value)
                return;
            floor.Value = requested;
            detectAt = nextProjection = 0d;
            markers.Clear();
        }

        public void RequestExit()
        {
            if (IsOwner && IsAstralActive)
                book.RequestClose();
        }

        public void ForceExit()
        {
            if (IsServer && IsAstralActive)
                book.EndAstral();
        }

        private void OnModalChanged()
        {
            if (IsServer && !IsAstralActive && !NetworkManager.ShutdownInProgress)
            {
                markers.Clear();
                ability.Value = AstralAbility.None;
                detectAt = 0d;
            }
            SetActive(IsAstralActive);
        }

        private void OnGUI()
        {
            if (!IsSpawned || !IsOwner || NetworkManager.ServerTime.Time >= scareUntil.Value) return;
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "The ghost noticed you");
        }

        private void SetActive(bool active)
        {
            if (wasActive == active)
                return;

            wasActive = active;
            if (view != null)
                view.ShowAstral(active);
            AstralStateChanged?.Invoke(active);
            if (active)
                EnteredAstral?.Invoke();
            else
                ExitedAstral?.Invoke();
        }
    }
}
