using System;
using ThereIsNoGhostHere.Ghosts;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Kam
{
    public enum KamTaskType : byte { RestoreLights, UnlockDoor, RemoveRadioStatic }
    public enum KamTaskState : byte { Inactive, Active, InProgress }
    public enum KamTaskLocation : byte { ElectricalPanel, Book }

    public sealed class KamTasks : NetworkBehaviour
    {
        [Serializable]
        private sealed class TaskSettings
        {
            public KamTaskLocation location;
            [Min(0)] public int reward = 1;
        }

        [SerializeField] private TaskSettings[] settings =
        {
            new() { location = KamTaskLocation.ElectricalPanel },
            new() { location = KamTaskLocation.Book },
            new() { location = KamTaskLocation.Book }
        };
        [SerializeField, Min(0)] private int startingPoints;
        [SerializeField, Min(1)] private int eventsPerTier = 2;
        [SerializeField, Range(0, .2f)] private float doorLatencyTolerance = .09f;
        [SerializeField, Range(.05f, .3f)] private float doorMinimumHold = .12f;
        [SerializeField, Range(.02f, .2f)] private float minimumControlInterval = .055f;
        [SerializeField] private KamPuzzleTier[] tiers =
        {
            new() { wirePairs = 3, doorPeriod = 3.4f, doorHalfZone = .21f, radioTolerance = 20 },
            new() { wirePairs = 4, wireObstacles = true, doorLanes = 2, doorPeriod = 2.7f, doorHalfZone = .16f, radioTolerance = 13, harmonics = 2 },
            new() { wirePairs = 5, wireObstacles = true, orderedWires = true, wireTimeLimit = 35f, doorLanes = 3, doorPeriod = 2.15f, doorHalfZone = .105f, radioTolerance = 8, radioPhase = true, harmonics = 3 },
            new() { wirePairs = 6, wireObstacles = true, orderedWires = true, wireTimeLimit = 45f, wireWindowPeriod = 3f, doorLanes = 3, doorPeriod = 1.95f, doorHalfZone = .10f, doorHold = true, radioTolerance = 5, radioPhase = true, radioHold = 3f, harmonics = 4 }
        };

        private NetworkList<byte> states;
        private readonly NetworkVariable<int> points = new();
        private readonly BookReadingSession[] workers = new BookReadingSession[3];
        private GhostDoor lockedDoor;
        private int difficulty;

        public int Points => points.Value;
        public int DifficultyTier => Mathf.Clamp(difficulty / Mathf.Max(1, eventsPerTier), 0, tiers.Length - 1) + 1;
        public KamPuzzleTier GetTier(int index) => tiers[Mathf.Clamp(index, 0, tiers.Length - 1)];
        internal float DoorLatencyTolerance => doorLatencyTolerance;
        internal float DoorMinimumHold => doorMinimumHold;
        internal float MinimumControlInterval => minimumControlInterval;
        public bool IsPowerOut => GetState(KamTaskType.RestoreLights) != KamTaskState.Inactive;
        public event Action Changed;
        public event Action<KamTaskType> TaskCompleted;

        private void Awake() => states = new NetworkList<byte>();

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                ResetRound();

            states.OnListChanged += OnTaskChanged;
            points.OnValueChanged += OnPointsChanged;
        }

        public override void OnNetworkDespawn()
        {
            states.OnListChanged -= OnTaskChanged;
            points.OnValueChanged -= OnPointsChanged;
            Array.Clear(workers, 0, workers.Length);
            lockedDoor = null;
        }

        public static string DisplayName(KamTaskType task) => task switch
        {
            KamTaskType.RestoreLights => "Restore Lights",
            KamTaskType.UnlockDoor => "Unlock Door",
            KamTaskType.RemoveRadioStatic => "Remove Radio Static",
            _ => string.Empty
        };

        public KamTaskState GetState(KamTaskType task) =>
            (int)task < states.Count ? (KamTaskState)states[(int)task] : KamTaskState.Inactive;

        public bool UsesLocation(KamTaskType task, KamTaskLocation location) =>
            (int)task < settings.Length && settings[(int)task].location == location;

        public bool ReportPowerOutage()
        {
            if (!Activate(KamTaskType.RestoreLights))
                return false;

            IncreaseDifficulty();
            return true;
        }

        internal bool TryLockDoor(GhostDoor door)
        {
            const KamTaskType task = KamTaskType.UnlockDoor;
            if (!CanActivate(task) || door == null || !door.TryLock())
                return false;

            lockedDoor = door;
            states[(int)task] = (byte)KamTaskState.Active;
            return true;
        }

        public bool ReportRadioInterference() => Activate(KamTaskType.RemoveRadioStatic);

        private bool CanActivate(KamTaskType task) =>
            !ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked &&
            IsServer && IsSpawned && !NetworkManager.ShutdownInProgress && GetState(task) == KamTaskState.Inactive;

        private bool Activate(KamTaskType task)
        {
            if (!CanActivate(task))
                return false;

            states[(int)task] = (byte)KamTaskState.Active;
            return true;
        }

        internal bool Reserve(KamTaskType task, BookReadingSession worker)
        {
            if (!IsServer || GetState(task) != KamTaskState.Active)
                return false;

            workers[(int)task] = worker;
            states[(int)task] = (byte)KamTaskState.InProgress;
            return true;
        }

        internal void Release(KamTaskType task, BookReadingSession worker, bool completed)
        {
            if (!IsServer || !IsSpawned || NetworkManager.ShutdownInProgress || workers[(int)task] != worker)
                return;

            workers[(int)task] = null;
            bool restoreDoor = completed && task == KamTaskType.UnlockDoor &&
                !ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked;
            if (restoreDoor)
            {
                lockedDoor.Unlock();
                lockedDoor = null;
            }
            states[(int)task] = (byte)(completed ? KamTaskState.Inactive : KamTaskState.Active);
            if (!completed || ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked)
                return;

            points.Value += settings[(int)task].reward;
            IncreaseDifficulty();
            TaskCompleted?.Invoke(task);
        }

        private void IncreaseDifficulty()
        {
            if (DifficultyTier < tiers.Length)
                difficulty++;
        }

        public bool HasPoints(int amount) => !ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked && IsServer && IsSpawned && amount >= 0 && Points >= amount;

        public bool TrySpendPoints(int amount)
        {
            if (!HasPoints(amount))
                return false;

            points.Value -= amount;
            return true;
        }

        public void ResetRound()
        {
            if (!IsServer || !IsSpawned)
                return;

            foreach (BookReadingSession worker in workers)
                if (worker != null)
                    worker.CancelAttempt();

            Array.Clear(workers, 0, workers.Length);
            lockedDoor = null;
            states.Clear();
            for (int i = 0; i < workers.Length; i++)
                states.Add((byte)KamTaskState.Inactive);

            difficulty = 0;
            points.Value = startingPoints;
        }

        private void OnTaskChanged(NetworkListEvent<byte> change) => Changed?.Invoke();
        private void OnPointsChanged(int previous, int current) => Changed?.Invoke();
    }
}
