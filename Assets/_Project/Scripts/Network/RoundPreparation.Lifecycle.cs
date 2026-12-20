using System;
using System.Collections.Generic;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Player;
using ThereIsNoGhostHere.Rituals;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Networking
{
    public enum DefeatReason : byte { None, TimeExpired, NoAliveField }

    public sealed partial class RoundPreparation
    {
        public const double RoundDuration = 1200d;
        public const double RitualPenalty = 60d;
        [SerializeField, Min(1f)] private float cancellationDisplaySeconds = 5f;
        private readonly NetworkVariable<int> ritualProgress = new();
        private readonly NetworkVariable<DefeatReason> defeatReason = new();
        private readonly HashSet<ulong> deadFields = new();
        private readonly Dictionary<ulong, uint> lastFailures = new();
        private double roundStarted;
        private double advancedTime;
        private double deductedTime;
        private double frozenElapsed;
        public int RitualProgress => ritualProgress.Value;
        public DefeatReason Defeat => defeatReason.Value;
        public bool HasOutcome => Stage == PreparationStage.Victory || Stage == PreparationStage.Defeat;
        public double CancellationSecondsRemaining => IsSpawned && Stage == PreparationStage.Cancelled
            ? Math.Max(0d, deadline.Value - manager.ServerTime.Time) : 0d;
        internal bool ClockRunning => IsServer && Stage == PreparationStage.ActiveRound;
        internal double Elapsed => ClockRunning ? Time.realtimeSinceStartupAsDouble - roundStarted + advancedTime : frozenElapsed;
        private double Remaining => Math.Max(0d, RoundDuration - Elapsed - deductedTime);
        public event Action<ulong> FirstRitualSucceeded;
        public event Action<ulong> DevilArrival;

        private void StartRound(ulong id, NetworkObject player)
        {
            if (!IsServer || id != RoundId || Stage != PreparationStage.AwaitingFirstEntry)
                return;
            roundStarted = Time.realtimeSinceStartupAsDouble;
            stage.Value = PreparationStage.ActiveRound;
        }

        internal bool CanEvaluateRitual()
        {
            if (!ClockRunning) return false;
            if (Remaining > 0d) return true;
            Conclude(DefeatReason.TimeExpired);
            return false;
        }

        internal void RecordRitualFailure(ulong id, RitualCircle circle, uint attempt)
        {
            if (id != RoundId || !ClockRunning || attempt == 0 || !items.IsCurrentCircle(circle) ||
                circle.Stage != RitualStage.Failed ||
                (lastFailures.TryGetValue(circle.NetworkObjectId, out uint previous) && attempt <= previous))
                return;
            lastFailures[circle.NetworkObjectId] = attempt;
            deductedTime += RitualPenalty;
            if (Remaining <= 0d) Conclude(DefeatReason.TimeExpired);
        }

        internal void RecordRitualSuccess(int completed)
        {
            if (!ClockRunning || completed != RitualProgress + 1) return;
            ritualProgress.Value = completed;
            if (completed == 1) FirstRitualSucceeded?.Invoke(RoundId);
            if (completed == 2) Conclude(DefeatReason.None);
        }

        private void TickRound()
        {
            if (!ClockRunning) return;
            if (Remaining <= 0d)
            {
                Conclude(DefeatReason.TimeExpired);
                return;
            }

            int fields = 0;
            int incapacitated = 0;
            for (int i = 0; i < ParticipantCount; i++)
            {
                LobbyParticipant participant = ParticipantAt(i);
                if (participant.Role != PlayerRole.Field) continue;
                fields++;
                bool downed = false;
                if (TryGetPlayer(participant.ClientId, out var player) &&
                    player.TryGetComponent(out PlayerStateController state))
                {
                    downed = state.IsDowned;
                    if (state.IsDead)
                        deadFields.Add(participant.ClientId);
                }
                if (downed || deadFields.Contains(participant.ClientId)) incapacitated++;
            }
            if (fields > 0 && incapacitated == fields) Conclude(DefeatReason.NoAliveField);
        }

        private void Conclude(DefeatReason reason)
        {
            if (!ClockRunning) return;
            frozenElapsed = Elapsed;
            defeatReason.Value = reason;
            stage.Value = reason == DefeatReason.None ? PreparationStage.Victory : PreparationStage.Defeat;
            SuspendGameplay();
            if (reason == DefeatReason.TimeExpired) DevilArrival?.Invoke(RoundId);
        }

        private void CancelForKamDeparture()
        {
            if (!ClockRunning || manager.ShutdownInProgress) return;
            frozenElapsed = Elapsed;
            deadline.Value = manager.ServerTime.Time + Mathf.Max(1f, cancellationDisplaySeconds);
            stage.Value = PreparationStage.Cancelled;
            SuspendGameplay();
        }

        private void SuspendGameplay()
        {
            gameplayCursorReleased = false;
            ghost.SuspendRound();
            foreach (var client in manager.ConnectedClientsList)
            {
                var player = client.PlayerObject;
                if (player == null || !player.IsSpawned) continue;
                player.GetComponent<MedkitRevival>().CancelForRoundEnd();
                player.GetComponent<BookReadingSession>().CloseAll();
                player.GetComponent<PlayerMovement>().ClearModalMovementInput();
            }
        }

        public void RequestReturnToLobby() => ReturnRpc(RoundId);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ReturnRpc(ulong id, RpcParams request = default)
        {
            if (!IsServer || !HasOutcome || id != RoundId || request.Receive.SenderClientId != Leader ||
                !TryGetPlayer(Leader, out _)) return;
            stage.Value = PreparationStage.Resetting;
        }

        private void ResetForLobby()
        {
            roundId.Value = ++sequence;
            var connected = new List<ulong>(manager.ConnectedClientsIds);
            foreach (ulong id in connected)
                if (TryGetPlayer(id, out var player))
                    player.Despawn();

            ghost.ResetRoundContent();
            items.ResetRoundContent();
            FindFirstObjectByType<KamTasks>().ResetRound();
            participants.Clear();
            seats.Clear();
            ClearRoundClock();
            foreach (ulong id in connected)
            {
                int station = FindOpenStation();
                seats.Add(id, station);
                Transform spawn = spawnPositions[station];
                var instance = Instantiate(manager.NetworkConfig.PlayerPrefab, spawn.position, spawn.rotation);
                instance.GetComponent<NetworkObject>().SpawnAsPlayerObject(id, destroyWithScene: true);
                participants.Add(new LobbyParticipant { ClientId = id, Station = station });
            }
            SetLeader();
            stage.Value = PreparationStage.WaitingForPlayers;
        }

        private void ClearRoundClock()
        {
            deadFields.Clear();
            lastFailures.Clear();
            roundStarted = advancedTime = deductedTime = frozenElapsed = 0d;
            ritualProgress.Value = 0;
            defeatReason.Value = DefeatReason.None;
            firstEntry.Value = false;
            deadline.Value = 0d;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public double DebugRemainingSeconds => IsServer && ClockRunning ? Remaining : 0;
        public bool TryDebugAdvanceRound(double seconds)
        {
            if (!ClockRunning || double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0d ||
                seconds > RoundDuration) return false;
            advancedTime += seconds;
            TickRound();
            return true;
        }
#endif
    }
}

