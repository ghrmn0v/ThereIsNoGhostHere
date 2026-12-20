using System;
using System.Collections.Generic;
using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Kam;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    public enum RitualStage : byte { Waiting, Ready, InProgress, Evaluating, Failed, Succeeded, Transition }
    public enum RitualCue : byte { Ignite, Cross, Extinguish, Sanctify, Spread, Fail, Succeed }

    public sealed partial class RitualCircle
    {
        [SerializeField, Min(.1f)] private float crossingSeconds = 3f;
        private const float FailureFeedbackSeconds = 2f;
        private uint failedAttempt;
        [SerializeField] private Transform itemSide;
        [SerializeField] private Transform actionSide;

        private readonly NetworkVariable<int> presentation = new();
        private readonly Dictionary<ulong, (float Time, Vector3 Position)> crossingStarts = new();
        [SerializeField, Min(1f)] private float successFeedbackSeconds = 8f;
        private ItemSpawnManager spawns;
        private RitualDefinition definition;
        private Transform anchor;
        private bool isFire;
        private WorldItem sanctified;
        private float nextStageTime;
        private bool supplyDirty;
        private float flareUntil;
        private ParticleSystem fireEffect;
        private Transform[] failureBeams;
        private Transform leftRegion;
        private Transform rightRegion;

        public RitualStage Stage => (RitualStage)(presentation.Value & 7);
        internal static RitualCircle Active { get; private set; }
        public event Action<RitualCue> Cue;

        internal void ConfigureExecution(ItemSpawnManager manager, RitualDefinition ritual, Transform roomAnchor, bool fire)
        {
            spawns = manager;
            definition = ritual;
            anchor = roomAnchor;
            isFire = fire;
            Active = this;
        }

        private bool IsEligible(NetworkObject player) =>
            IsServer && IsSpawned && Active == this && !NetworkManager.ShutdownInProgress &&
            !ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked && IsField(player) && player.GetComponent<PlayerStateController>().IsAlive;

        internal void OnRequiredItemDespawned(WorldItem item)
        {
            if (definition != null && item.Data == definition.RequiredItem)
                supplyDirty = true;
        }

        internal void OnSlotsChanged()
        {
            if (ActionStarted)
                return;

            bool filled = true;
            foreach (RitualSlot slot in slots)
                filled &= slot.PlacedItem != null && slot.PlacedItem.IsSpawned;

            SetStage(filled || (!isFire && sanctified != null && sanctified.IsSpawned)
                ? RitualStage.Ready : RitualStage.Waiting);
        }

        internal void OnItemPlaced(WorldItem item)
        {
            if (!isFire && item.Data == definition.RequiredItem)
            {
                sanctified = item;
                item.MarkSacred();
                PlayCueRpc(RitualCue.Sanctify);
            }
            OnSlotsChanged();
        }

        internal void TryIgnite(NetworkObject player, int pocketIndex)
        {
            if (!isFire || Stage != RitualStage.Ready || !IsEligible(player))
                return;

            var storage = player.GetComponent<PlayerItemStorage>();
            if (pocketIndex != PlayerItemStorage.LighterSlot || pocketIndex != storage.ServerSelectedPocketIndex)
                return;

            WorldItem lighter = storage.GetPocketItem(pocketIndex);
            if (lighter == null || !lighter.IsSpawned || lighter.Carrier != player || lighter.Data.ItemId != "lighter")
                return;

            crossingStarts.Clear();
            SetStage(RitualStage.InProgress);
            PlayCueRpc(RitualCue.Ignite);
        }

        internal void RecordMovement(NetworkObject player, Vector3 previous, Vector3 current)
        {
            if (Stage != RitualStage.InProgress || !isFire)
                return;

            ulong id = player.OwnerClientId;
            if (!IsEligible(player))
            {
                crossingStarts.Remove(id);
                return;
            }

            bool inLeft = InRegion(leftRegion, current);
            if (inLeft && !InRegion(leftRegion, previous))
            {
                crossingStarts[id] = (Time.time, current);
                return;
            }

            if (!crossingStarts.TryGetValue(id, out var start))
                return;

            Vector3 local = visual.InverseTransformPoint(current);
            if ((previous - start.Position).sqrMagnitude > .04f || Time.time - start.Time > crossingSeconds ||
                Mathf.Abs(local.z) > .62f || local.y < -.20f || local.y > 1.25f)
            {
                crossingStarts.Remove(id);
                return;
            }

            crossingStarts[id] = (start.Time, current);
            if (!InRegion(rightRegion, current) || InRegion(rightRegion, previous))
                return;

            SetStage(RitualStage.Evaluating);
            PlayCueRpc(RitualCue.Cross);
            PlayCueRpc(RitualCue.Extinguish);
            bool correct = Array.TrueForAll(slots, slot => slot.PlacedItem != null &&
                slot.PlacedItem.IsSpawned && slot.PlacedItem.Data == definition.RequiredItem);
            Evaluate(correct);
        }

        private static bool InRegion(Transform region, Vector3 point)
        {
            Vector3 local = region.InverseTransformPoint(point);
            return Mathf.Abs(local.x) <= .30f && Mathf.Abs(local.z) <= .62f &&
                local.y >= -.20f && local.y <= 1.25f;
        }

        internal void TrySpread(NetworkObject player, PlayerItemStorage storage, WorldItem milk)
        {
            if (isFire || Stage != RitualStage.Ready || !IsEligible(player) || milk != sanctified ||
                milk.Carrier != player || !milk.IsSacred || storage.InventoryItem != milk)
                return;

            SetStage(RitualStage.Evaluating);
            bool correctLocation = RitualRoom.Contains(anchor, player.transform.position) &&
                transform.InverseTransformPoint(player.transform.position).x < 0f;
            storage.ConsumeRitualInventory(milk);
            sanctified = null;
            PlayCueRpc(RitualCue.Spread);
            Evaluate(correctLocation);
        }

        private int IncorrectRunes()
        {
            foreach (var client in NetworkManager.ConnectedClientsList)
            {
                NetworkObject player = client.PlayerObject;
                if (player == null || !player.IsSpawned || !player.GetComponent<PlayerRoleController>().IsKam ||
                    !player.GetComponent<PlayerStateController>().IsAlive)
                    continue;

                var book = player.GetComponent<BookReadingSession>();
                book.GetSelectedGlyphs(out int mainRune, out int itemRune, out int actionRune);
                int main = RuneError(mainRune, layout.Value % 3, 1);
                int item = RuneError(itemRune, layout.Value / 3 % 3, 2);
                int action = RuneError(actionRune, layout.Value / 9 % 3, 4);
                book.PublishRuneResults(Result(main), Result(item), Result(action));
                return main | item | action;
            }
            return 8;
        }

        private static int Result(int error) => error == 8 ? 0 : error == 0 ? 1 : 2;

        private static int RuneError(int selection, int expected, int bit) =>
            selection < 0 ? 8 : selection == expected ? 0 : bit;

        private void Evaluate(bool correctAction)
        {
            var round = ThereIsNoGhostHere.Networking.RoundPreparation.Current;
            if (round != null && !round.CanEvaluateRitual()) return;
            int incorrect = IncorrectRunes();
            foreach (RitualSlot slot in slots)
                slot.ClearAfterAction(consume: isFire);

            crossingStarts.Clear();
            if (correctAction && incorrect == 0)
            {
                SetStage(RitualStage.Succeeded);
                PlayCueRpc(RitualCue.Succeed);
                nextStageTime = Time.time + successFeedbackSeconds;
                spawns.RegisterSuccessfulRitual(this);
            }
            else
            {
                SetStage(RitualStage.Failed, incorrect & 7);
                PlayCueRpc(RitualCue.Fail);
                nextStageTime = Time.time + FailureFeedbackSeconds;
                if (round != null) round.RecordRitualFailure(round.RoundId, this, ++failedAttempt);
                if (round == null || !round.HasOutcome) spawns.EnsureCurrentRitualSupply();
            }
        }

        private void UpdateExecution()
        {
            if (fireEffect != null)
            {
                var emission = fireEffect.emission;
                emission.rateOverTime = Time.time < flareUntil ? 95f : 35f;
            }

            if (!IsServer || !IsSpawned || Active != this || NetworkManager.ShutdownInProgress ||
                ThereIsNoGhostHere.Networking.RoundPreparation.GameplayBlocked)
                return;

            if (supplyDirty && !ActionStarted)
            {
                foreach (RitualSlot slot in slots)
                    slot.RemoveMissingItem();
                OnSlotsChanged();
                if (Time.time >= nextStageTime)
                {
                    supplyDirty = !spawns.EnsureCurrentRitualSupply();
                    nextStageTime = Time.time + 1f;
                }
            }

            if (Stage == RitualStage.InProgress)
                foreach (var client in NetworkManager.ConnectedClientsList)
                    if (!IsEligible(client.PlayerObject))
                        crossingStarts.Remove(client.ClientId);

            if (Stage == RitualStage.Failed && Time.time >= nextStageTime)
            {
                if (spawns.EnsureCurrentRitualSupply())
                {
                    supplyDirty = false;
                    SetStage(RitualStage.Waiting);
                }
                else
                    nextStageTime = Time.time + 1f;
            }
            else if ((Stage == RitualStage.Succeeded || Stage == RitualStage.Transition) && Time.time >= nextStageTime)
            {
                SetStage(RitualStage.Transition);
                nextStageTime = Time.time + 1f;
                spawns.AdvanceCompletedRitual(this);
            }
        }

        private void SetStage(RitualStage stage, int beams = 0) => presentation.Value = (int)stage | (beams << 3);

        private void OnPresentationChanged(int before, int after) => RefreshExecutionVisuals();

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void PlayCueRpc(RitualCue cue)
        {
            if (cue == RitualCue.Cross)
                flareUntil = Time.time + .5f;
            Cue?.Invoke(cue);
        }

        private void RefreshExecutionVisuals()
        {
            if (main == null)
                return;

            if (leftRegion == null)
            {
                leftRegion = CreateRegion("ItemSideRegion", itemSide, -1.25f);
                rightRegion = CreateRegion("ActionSideRegion", actionSide, 1.25f);
            }

            if (fireEffect == null && Stage == RitualStage.InProgress && !UnityEngine.Application.isBatchMode)
            {
                Transform fire = Child("SacredFire", Vector3.up * .06f);
                fireEffect = RitualEffects.CreateParticles(fire.gameObject, ringMaterial, new Color(.14f, .52f, 1f), 35f);
            }

            if (fireEffect != null)
                fireEffect.gameObject.SetActive(Stage == RitualStage.InProgress);

            Color ring = Stage == RitualStage.Failed ? Color.red :
                Stage is RitualStage.Succeeded or RitualStage.Transition ? new Color(.22f, 1f, .58f) : Color.white;
            foreach (LineRenderer line in visual.GetComponentsInChildren<LineRenderer>(true))
                RitualEffects.SetTint(line, line.name.StartsWith("RuneFailureBeam", StringComparison.Ordinal)
                    ? Color.red : ring == Color.white ? new Color(.18f, .82f, 1f) : ring);

            if (failureBeams == null || failureBeams[0] == null)
            {
                    failureBeams = new Transform[3];
                    for (int i = 0; i < failureBeams.Length; i++)
                    {
                        float x = i == 0 ? 0f : i == 1 ? -.98f : .98f;
                        Transform beam = Child("RuneFailureBeam_" + i, new Vector3(x, .05f, 0f));
                        var line = beam.gameObject.AddComponent<LineRenderer>();
                        line.sharedMaterial = ringMaterial;
                        line.useWorldSpace = false;
                        line.widthMultiplier = .09f;
                        RitualEffects.SetTint(line, Color.red);
                        line.positionCount = 2;
                        line.SetPosition(0, Vector3.zero);
                        line.SetPosition(1, Vector3.up * 1.6f);
                        failureBeams[i] = beam;
                    }
            }

            for (int i = 0; i < failureBeams.Length; i++)
                failureBeams[i].gameObject.SetActive(Stage == RitualStage.Failed && (presentation.Value & (8 << i)) != 0);
            RefreshLocalVisibility();
        }

        private Transform CreateRegion(string name, Transform reference, float fallbackX)
        {
            Vector3 position = reference == null ? Vector3.right * fallbackX : visual.InverseTransformPoint(reference.position);
            Transform region = Child(name, position);
            var collider = region.gameObject.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.center = Vector3.up * .525f;
            collider.size = new Vector3(.6f, 1.45f, 1.24f);
            return region;
        }
    }
}
