using System;
using ThereIsNoGhostHere.Input;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Networking;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Kam
{
    [DisallowMultipleComponent]
    public sealed class BookReadingSession : NetworkBehaviour
    {
        private enum ReadingMode : byte { Closed, Book, Astral }

        private readonly NetworkVariable<ReadingMode> mode = new(ReadingMode.Closed,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<KamAttempt> attempt = new(default,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> ritualGuide = new(-1,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> selectedRunes = new(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> runeResults = new(0,
            NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        private ItemSpawnManager itemSpawns;
        private BookStation sceneBook;
        private BookStation activeBook;
        private KamTaskStation activePanel;
        private BookReadingView view;
        private PlayerRoleController role;
        private PlayerStateController state;
        private PlayerInputReader input;
        private PlayerLook look;
        private PlayerMovement movement;
        private uint nextAttemptId;
        private double stageEnds;
        private double nextControlTime;

        public bool IsReading => mode.Value == ReadingMode.Book;
        public bool IsAstralModal => mode.Value == ReadingMode.Astral;
        public bool IsModalActive => mode.Value != ReadingMode.Closed || Attempt.Stage != KamAttemptStage.Closed;
        internal bool CanBeginAstral => IsAuthorized && IsReading && CanReadAtBook() &&
            Attempt.Stage == KamAttemptStage.Closed;
        public KamAttempt Attempt => attempt.Value;
        public double PuzzleTime => NetworkManager.ServerTime.Time;
        public KamTasks Tasks { get; private set; }
        public RuneSelection Runes { get; } = new();
        public event Action<bool> ReadingChanged;
        public event Action ModalChanged;

        private bool IsAuthorized => !ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked && IsServer && IsSpawned && NetworkObject.IsPlayerObject &&
            !NetworkManager.ShutdownInProgress && role.IsKam && state.IsAlive;

        private void Awake()
        {
            role = GetComponent<PlayerRoleController>();
            state = GetComponent<PlayerStateController>();
            input = GetComponent<PlayerInputReader>();
            look = GetComponent<PlayerLook>();
            movement = GetComponent<PlayerMovement>();
        }

        protected override void OnNetworkPostSpawn()
        {
            base.OnNetworkPostSpawn();
            sceneBook = FindFirstObjectByType<BookStation>();
            Tasks = FindFirstObjectByType<KamTasks>();
            itemSpawns = FindFirstObjectByType<ItemSpawnManager>();
            if (sceneBook != null && TryGetComponent(out CharacterController controller))
                sceneBook.IgnorePlayerCollision(controller);

            if (IsServer)
            {
                mode.Value = ReadingMode.Closed;
                ritualGuide.Value = -1;
                attempt.Value = default;
            }

            if (IsServer || IsOwner)
            {
                role.RoleChanged += OnRoleChanged;
                mode.OnValueChanged += OnReadingModeChanged;
                attempt.OnValueChanged += OnAttemptChanged;
            }

            if (IsServer)
                state.StateChanged += OnStateChanged;

            if (IsOwner)
            {
                selectedRunes.OnValueChanged += OnSelectedRunesChanged;
                runeResults.OnValueChanged += OnRuneResultsChanged;
                Runes.Reset();
                view = FindFirstObjectByType<BookReadingView>();
                ritualGuide.OnValueChanged += OnGuideChanged;
                UpdateVisibility();
                RefreshLocalModal();
            }
        }

        public override void OnNetworkPreDespawn()
        {
            if (IsServer && !NetworkManager.ShutdownInProgress)
                CloseAll();
            base.OnNetworkPreDespawn();
        }

        public override void OnNetworkDespawn()
        {
            ritualGuide.OnValueChanged -= OnGuideChanged;
            role.RoleChanged -= OnRoleChanged;
            state.StateChanged -= OnStateChanged;
            mode.OnValueChanged -= OnReadingModeChanged;
            attempt.OnValueChanged -= OnAttemptChanged;
            activeBook = null;
            activePanel = null;
            if (IsOwner)
            {
                if (sceneBook != null)
                    sceneBook.SetLocalVisible(false);
                if (input.ModalInputBlocked)
                {
                    input.SetModalInputBlocked(false);
                    look.SetModalCursor(true);
                }
                if (view != null)
                    view.SetSession(null);
            }

            if (IsOwner)
            {
                selectedRunes.OnValueChanged -= OnSelectedRunesChanged;
                runeResults.OnValueChanged -= OnRuneResultsChanged;
            }
            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsSpawned || !IsModalActive)
                return;

            if (IsServer)
                UpdateAuthoritativeModal();

            if (IsOwner && IsModalActive && input.CursorUnlockPressed)
                RequestClose();
        }

        private bool CanReadAtBook() => activeBook != null && activeBook.IsSpawned &&
            activeBook.isActiveAndEnabled && activeBook.IsWithinReadingRange(NetworkObject);

        private bool HasAttemptAccess() => IsAuthorized && Tasks != null && Tasks.IsSpawned &&
            (activePanel != null
                ? activePanel.IsInRange(NetworkObject)
                : IsReading && CanReadAtBook());

        private void UpdateAuthoritativeModal()
        {
            if ((IsReading || IsAstralModal) && (!IsAuthorized || !CanReadAtBook()))
            {
                EndAstral();
                EndReading();
            }

            KamAttempt current = Attempt;
            if (current.Stage == KamAttemptStage.Closed)
                return;

            if (!HasAttemptAccess())
            {
                CancelAttempt();
                return;
            }

            double now = PuzzleTime;
            KamPuzzleTier tier = Tasks.GetTier(current.Tier);
            if (current.Stage == KamAttemptStage.Success)
            {
                if (now >= stageEnds)
                    CancelAttempt();
                return;
            }

            if (current.Task == KamTaskType.RestoreLights && tier.wireTimeLimit > 0 &&
                now - current.Started >= tier.wireTimeLimit)
                BeginChallenge(current.Task, current.Tier, retrying: true);
            else if (current.Task == KamTaskType.RemoveRadioStatic && current.HoldStarted > 0 &&
                     now - current.HoldStarted >= tier.radioHold && KamPuzzleRules.RadioMatches(current, tier))
                CompleteChallenge(current);
        }

        internal void BeginReading(BookStation book)
        {
            if (!IsAuthorized || book == null || !book.CanInteract(NetworkObject))
                return;

            activeBook = book;
            ritualGuide.Value = itemSpawns != null ? itemSpawns.GuideMapping : -1;
            mode.Value = ReadingMode.Book;
        }

        private void OnGuideChanged(int previous, int current)
        {
            if (IsReading && view != null)
                view.SetSession(this);
        }

        public string GetRitualInstructions()
        {
            if (!IsReading || !IsOwner || !role.IsKam || ritualGuide.Value < 0 || itemSpawns == null)
                return string.Empty;

            int code = ritualGuide.Value;
            int main = GlyphIndex(Runes.Main);
            int item = GlyphIndex(Runes.Item);
            int action = GlyphIndex(Runes.Action);
            var description = new System.Text.StringBuilder();
            const string noText = "[Temporary symbol — no documented instruction.]";
            if (main >= 0)
                description.AppendLine(main == code % 3 ? itemSpawns.SacredFire.MainRune.Instruction : noText);
            if (item >= 0)
                description.AppendLine(item == code / 3 % 3 ? itemSpawns.SacredFire.ItemInstruction :
                    item == code / 9 % 3 ? itemSpawns.SacredMilk.ItemInstruction : noText);
            if (action >= 0)
                description.AppendLine(action == code / 27 % 3 ? itemSpawns.SacredFire.ActionInstruction :
                    action == code / 81 % 3 ? itemSpawns.SacredMilk.ActionInstruction : noText);

            return description.Length == 0 ? "Select a Main Rune to begin." : description.ToString();
        }

        internal void GetSelectedGlyphs(out int main, out int item, out int action)
        {
            int value = selectedRunes.Value;
            main = value % 4 - 1;
            item = value / 4 % 4 - 1;
            action = value / 16 % 4 - 1;
        }

        public void RequestRune(RuneEntry rune)
        {
            if (IsOwner && IsReading && rune != null)
                SelectRuneRpc(RoundPreparation.GameplayRequestRoundId, rune.category, GlyphIndex(rune));
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void SelectRuneRpc(ulong roundId, RuneCategory category, int glyph, RpcParams rpcParams = default)
        {
            if (!IsAuthorized || !RoundPreparation.IsCurrentGameplayRequest(roundId) ||
                rpcParams.Receive.SenderClientId != OwnerClientId || !IsReading ||
                !CanReadAtBook() || Attempt.Stage != KamAttemptStage.Closed || glyph < 0 || glyph >= 3)
                return;

            GetSelectedGlyphs(out int main, out int item, out int action);
            int symbol = glyph + 1;
            switch (category)
            {
                case RuneCategory.Main when main != glyph:
                    runeResults.Value = 0;
                    selectedRunes.Value = symbol;
                    break;
                case RuneCategory.Item when main >= 0 && item != glyph:
                    runeResults.Value &= 3;
                    selectedRunes.Value = main + 1 + 4 * symbol;
                    break;
                case RuneCategory.Action when item >= 0 && action != glyph:
                    runeResults.Value &= 15;
                    selectedRunes.Value = main + 1 + 4 * (item + 1) + 16 * symbol;
                    break;
            }
        }

        public int GetRuneResult(RuneCategory category) => (runeResults.Value >> (2 * (int)category)) & 3;

        internal void PublishRuneResults(int main, int item, int action)
        {
            if (IsAuthorized)
                runeResults.Value = main | (item << 2) | (action << 4);
        }

        internal void ClearRuneResults()
        {
            if (IsServer && IsSpawned)
                runeResults.Value = 0;
        }

        private void OnRuneResultsChanged(int previous, int current) => view?.RefreshRuneResults();

        private void OnSelectedRunesChanged(int previous, int current)
        {
            if (view == null)
                return;
            GetSelectedGlyphs(out int main, out int item, out int action);
            view.ApplyRunes(Runes, main, item, action);
        }

        private static int GlyphIndex(RuneEntry rune) =>
            rune == null || string.IsNullOrEmpty(rune.id) ? -1 : rune.id[rune.id.Length - 1] - '1';

        public bool CanStartPanelTask(KamTaskStation station) =>
            IsAuthorized && !IsModalActive && station != null && station.IsInRange(NetworkObject) &&
            CanReserve(station.Task, KamTaskLocation.ElectricalPanel);

        public bool TryStartPanelTask(KamTaskStation station) =>
            CanStartPanelTask(station) && StartAttempt(station.Task, station);

        public bool TryStartVanTask(KamTaskType task) =>
            IsAuthorized && IsReading && CanReadAtBook() && Attempt.Stage == KamAttemptStage.Closed &&
            CanReserve(task, KamTaskLocation.Book) && StartAttempt(task, null);

        private bool CanReserve(KamTaskType task, KamTaskLocation location) =>
            Tasks != null && Tasks.IsSpawned && Tasks.UsesLocation(task, location) &&
            Tasks.GetState(task) == KamTaskState.Active;

        private bool StartAttempt(KamTaskType task, KamTaskStation panel)
        {
            if (!Tasks.Reserve(task, this))
                return false;

            activePanel = panel;
            BeginChallenge(task, Tasks.DifficultyTier - 1, retrying: false);
            return true;
        }

        private void BeginChallenge(KamTaskType task, int tierIndex, bool retrying)
        {
            KamPuzzleTier tier = Tasks.GetTier(tierIndex);
            nextControlTime = 0d;
            attempt.Value = new KamAttempt
            {
                Id = ++nextAttemptId,
                Task = task,
                Tier = (byte)tierIndex,
                Stage = KamAttemptStage.Playing,
                Seed = (byte)UnityEngine.Random.Range(0, 42),
                Started = PuzzleTime,
                Length = (byte)(task == KamTaskType.RestoreLights ? tier.wirePairs : tier.doorLanes),
                TargetA = UnityEngine.Random.Range(36, 85),
                TargetB = UnityEngine.Random.Range(36, 85),
                Retrying = retrying
            };
        }

        public void RequestVanTask(KamTaskType task)
        {
            if (IsSpawned && IsOwner && IsReading)
                RequestVanTaskRpc(RoundPreparation.GameplayRequestRoundId, task);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestVanTaskRpc(ulong roundId, KamTaskType task, RpcParams rpcParams = default)
        {
            if (RoundPreparation.IsCurrentGameplayRequest(roundId) && rpcParams.Receive.SenderClientId == OwnerClientId)
                TryStartVanTask(task);
        }

        public void SubmitPuzzleInput(uint attemptId, byte action, int first, int second)
        {
            if (IsSpawned && IsOwner)
                SubmitPuzzleInputRpc(RoundPreparation.GameplayRequestRoundId, attemptId, action, first, second);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitPuzzleInputRpc(ulong roundId, uint attemptId, byte action, int first, int second,
            RpcParams rpcParams = default)
        {
            KamAttempt current = Attempt;
            double now = PuzzleTime;
            if (!IsServer || !RoundPreparation.IsCurrentGameplayRequest(roundId) ||
                rpcParams.Receive.SenderClientId != OwnerClientId ||
                current.Stage != KamAttemptStage.Playing || current.Id != attemptId ||
                now < nextControlTime || !HasAttemptAccess())
                return;

            nextControlTime = now + Tasks.MinimumControlInterval;
            KamPuzzleTier tier = Tasks.GetTier(current.Tier);
            switch (current.Task)
            {
                case KamTaskType.RestoreLights: ConnectWire(current, tier, action, first, second, now); break;
                case KamTaskType.UnlockDoor: EnterDoorKey(current, tier, action, first, now); break;
                case KamTaskType.RemoveRadioStatic: AdjustRadio(current, tier, action, first, second, now); break;
            }
        }

        private void ConnectWire(KamAttempt current, KamPuzzleTier tier, byte action, int a, int b, double now)
        {
            if (action != 0 || a < 0 || a >= current.Length || b < 0 || b >= current.Length ||
                (current.Mask & (1 << a)) != 0 || !KamPuzzleRules.WireWindowOpen(current, tier, now))
                return;

            // Each pair occupies its own channel. Cross-channel connections and re-use are invalid.
            if (a != b || (tier.orderedWires && a != KamPuzzleRules.OrderedWire(current)))
            {
                BeginChallenge(current.Task, current.Tier, retrying: true);
                return;
            }
            current.Mask |= (byte)(1 << a);
            Advance(current);
        }

        private void EnterDoorKey(KamAttempt current, KamPuzzleTier tier, byte action, int key, double now)
        {
            if (action > 1 || key < 0 || key > 1 || (action == 1 && !current.Held))
                return;

            if (key != KamPuzzleRules.DoorKey(current, current.Progress) ||
                (action == 0 && (current.Held || !KamPuzzleRules.InDoorWindow(current, tier, now, Tasks.DoorLatencyTolerance))) ||
                (action == 1 && (now - current.HoldStarted < Tasks.DoorMinimumHold ||
                    !KamPuzzleRules.InDoorWindow(current, tier, now, Tasks.DoorLatencyTolerance))))
            {
                BeginChallenge(current.Task, current.Tier, retrying: true);
                return;
            }

            if (tier.doorHold && action == 0)
            {
                current.Held = true;
                current.HoldStarted = now;
                attempt.Value = current;
                return;
            }

            current.Held = false;
            current.HoldStarted = 0;
            Advance(current);
        }

        private void AdjustRadio(KamAttempt current, KamPuzzleTier tier, byte action, int frequency, int phase, double now)
        {
            if (action != 0 || frequency < 0 || frequency > 100 || phase < 0 || phase > 100)
                return;

            current.CurrentA = frequency;
            current.CurrentB = tier.radioPhase ? phase : 0;
            if (!KamPuzzleRules.RadioMatches(current, tier))
                current.HoldStarted = 0;
            else if (tier.radioHold <= 0)
            {
                CompleteChallenge(current);
                return;
            }
            else if (current.HoldStarted <= 0)
                current.HoldStarted = now;

            attempt.Value = current;
        }

        private void Advance(KamAttempt current)
        {
            current.Progress++;
            if (current.Progress >= current.Length)
                CompleteChallenge(current);
            else
                attempt.Value = current;
        }

        private void CompleteChallenge(KamAttempt current)
        {
            current.Stage = KamAttemptStage.Success;
            stageEnds = PuzzleTime + .8d;
            attempt.Value = current;
            Tasks.Release(current.Task, this, completed: true);
        }

        public void RequestClose()
        {
            if (IsSpawned && IsOwner && IsModalActive)
                RequestCloseRpc(RoundPreparation.GameplayRequestRoundId);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestCloseRpc(ulong roundId, RpcParams rpcParams = default)
        {
            if (!IsServer || !IsSpawned || NetworkManager.ShutdownInProgress ||
                !RoundPreparation.IsCurrentGameplayRequest(roundId) || rpcParams.Receive.SenderClientId != OwnerClientId)
                return;

            if (IsAstralModal)
                EndAstral();
            else if (Attempt.Stage != KamAttemptStage.Closed)
                CancelAttempt();
            else
                EndReading();
        }

        internal void CancelAttempt()
        {
            if (!IsServer || Attempt.Stage == KamAttemptStage.Closed)
                return;

            if (Tasks != null && Attempt.Stage != KamAttemptStage.Success)
                Tasks.Release(Attempt.Task, this, completed: false);

            activePanel = null;
            attempt.Value = default;
        }

        internal void BeginAstral() => mode.Value = ReadingMode.Astral;

        internal void EndAstral()
        {
            if (!IsAstralModal)
                return;

            activeBook = null;
            mode.Value = ReadingMode.Closed;
        }

        private void EndReading()
        {
            if (!IsReading)
                return;

            activeBook = null;
            mode.Value = ReadingMode.Closed;
        }

        private void OnRoleChanged(PlayerRole previous, PlayerRole current)
        {
            if (IsOwner)
                UpdateVisibility();
            if (IsServer && current != PlayerRole.Kam)
                CloseAll();
        }

        private void OnStateChanged(PlayerState previous, PlayerState current)
        {
            if (current != PlayerState.Alive)
                CloseAll();
        }

        internal void CloseAll()
        {
            if (!IsServer || !IsSpawned) return;
            EndAstral();
            EndReading();
            CancelAttempt();
        }

        private void UpdateVisibility()
        {
            if (sceneBook != null)
                sceneBook.SetLocalVisible(role.IsKam);
        }

        private void OnReadingModeChanged(ReadingMode previous, ReadingMode current)
        {
            OnModalChanged();
            if (previous == ReadingMode.Book || current == ReadingMode.Book)
                ReadingChanged?.Invoke(current == ReadingMode.Book);
        }

        private void OnAttemptChanged(KamAttempt previous, KamAttempt current) => OnModalChanged();

        private void OnModalChanged()
        {
            if (IsServer)
                movement.ClearModalMovementInput();
            if (IsOwner)
                RefreshLocalModal();
            ModalChanged?.Invoke();
        }

        private void RefreshLocalModal()
        {
            bool open = IsModalActive;
            if (input.ModalInputBlocked != open)
            {
                input.SetModalInputBlocked(open);
                look.SetModalCursor(input.AnyModalInputBlocked);
            }
            if (view != null)
                view.SetSession(open ? this : null);
        }
    }
}
