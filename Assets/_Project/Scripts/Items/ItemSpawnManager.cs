using System;
using System.Collections.Generic;
using Unity.Netcode;
using ThereIsNoGhostHere.Rituals;
using UnityEngine;

namespace ThereIsNoGhostHere.Items
{
    [DisallowMultipleComponent]
    public sealed class ItemSpawnManager : MonoBehaviour
    {
        [Serializable]
        private sealed class SpawnEntry
        {
            public ItemData item;
            public WorldItem prefab;
            [Min(0)] public int quantity;
            public bool startingEquipment;
        }

        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private SpawnEntry[] items;
        [SerializeField] private ItemSpawnPoint[] spawnPoints;
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 56;
        [SerializeField] private RitualDefinition sacredFire;
        [SerializeField] private RitualDefinition sacredMilk;
        [SerializeField] private RitualCircle ritualCirclePrefab;
        [SerializeField] private Transform[] ritualAnchors;

        private RitualCircle activeCircle;
        private Transform activeAnchor;
        private int mainGlyph, fireItemGlyph, milkItemGlyph, fireActionGlyph, milkActionGlyph;
        public RitualDefinition SacredFire => sacredFire;
        public RitualDefinition SacredMilk => sacredMilk;

        private RitualDefinition nextRitual;
        public RitualDefinition CurrentRitual { get; private set; }
        internal bool IsRoundContentReady => activeCircle != null && activeCircle.IsSpawned;
        public int CompletedRitualCount { get; private set; }
        public event Action RitualsCompleted;

        internal bool IsCurrentCircle(RitualCircle circle) => circle != null && circle == activeCircle;

        internal void RegisterSuccessfulRitual(RitualCircle circle)
        {
            if (!IsCurrentCircle(circle) || !networkManager.IsServer || networkManager.ShutdownInProgress ||
                CompletedRitualCount >= 2) return;
            CompletedRitualCount++;
            ThereIsNoGhostHere.Networking.RoundPreparation.Current?.RecordRitualSuccess(CompletedRitualCount);
            if (CompletedRitualCount == 2) RitualsCompleted?.Invoke();
        }

        internal bool AdvanceCompletedRitual(RitualCircle circle)
        {
            if (circle != activeCircle || !networkManager.IsServer || networkManager.ShutdownInProgress)
                return false;

            return CompletedRitualCount == 1 && TryPrepareNextRitual(CurrentRitual);
        }

        private readonly List<NetworkObject> spawnedItems = new();
        private bool initializationAttempted;

        private void Awake()
        {
            if (networkManager == null)
            {
                Debug.LogError("[ItemSpawn] Missing NetworkManager.", this);
                return;
            }

            if (FindFirstObjectByType<ThereIsNoGhostHere.Networking.RoundPreparation>() == null)
                networkManager.OnServerStarted += SpawnInitialItems;
            networkManager.OnServerStopped += ResetSession;
        }

        private void OnDestroy()
        {
            if (networkManager == null)
                return;

            networkManager.OnServerStarted -= SpawnInitialItems;
            networkManager.OnServerStopped -= ResetSession;
        }

        private void ResetSession(bool wasHost)
        {
            // NGO despawns and destroys the dynamically spawned objects on shutdown.
            spawnedItems.Clear();
            CompletedRitualCount = 0;
            initializationAttempted = false;
            CurrentRitual = null;
            nextRitual = null;
            activeCircle = null;
            activeAnchor = null;
        }

        internal void ResetRoundContent()
        {
            if (activeCircle != null && activeCircle.IsSpawned) activeCircle.NetworkObject.Despawn();
            foreach (var item in spawnedItems)
                if (item != null && item.IsSpawned) item.Despawn();
            ResetSession(false);
        }

        public void SpawnInitialItems()
        {
            if (networkManager == null || !networkManager.IsServer ||
                networkManager.ShutdownInProgress || initializationAttempted)
                return;

            initializationAttempted = true;
            int seed = useFixedSeed ? fixedSeed : Guid.NewGuid().GetHashCode();
            try
            {
                Physics.SyncTransforms();
                if (sacredFire == null || sacredMilk == null)
                    throw new InvalidOperationException("Both ritual definitions must be configured.");

                var random = new System.Random(seed);
                bool fireFirst = random.Next(2) == 0;
                CurrentRitual = fireFirst ? sacredFire : sacredMilk;
                nextRitual = fireFirst ? sacredMilk : sacredFire;
                mainGlyph = random.Next(3);
                fireItemGlyph = random.Next(3);
                milkItemGlyph = (fireItemGlyph + random.Next(1, 3)) % 3;
                fireActionGlyph = random.Next(3);
                milkActionGlyph = (fireActionGlyph + random.Next(1, 3)) % 3;
                if (ritualCirclePrefab == null || ritualAnchors == null ||
                    !RitualPlacement.TryFind(ritualAnchors, null, random, out activeAnchor,
                        out Vector3 circlePosition, out Quaternion circleRotation))
                    throw new InvalidOperationException("No valid ritual circle placement.");

                var plan = BuildSpawnPlan(random);
                int equipmentCount = 0;
                foreach (var placement in plan)
                {
                    Transform point = placement.point.transform;
                    WorldItem instance = Instantiate(placement.prefab, point.position, point.rotation);
                    NetworkObject networkItem = instance.NetworkObject;
                    spawnedItems.Add(networkItem);
                    networkItem.Spawn(destroyWithScene: true);
                    if (placement.point.StartingEquipment != null)
                        equipmentCount++;
                }

                SpawnCircle(circlePosition, circleRotation);
                Debug.Log($"[ItemSpawn] Seed {seed}. Spawned {plan.Count} items " +
                          $"({plan.Count - equipmentCount} indoor, {equipmentCount} equipment).", this);
            }
            catch (Exception exception)
            {
                foreach (NetworkObject item in spawnedItems)
                {
                    if (item == null)
                        continue;
                    if (item.IsSpawned)
                        item.Despawn();
                    else
                        Destroy(item.gameObject);
                }
                spawnedItems.Clear();
                Debug.LogError($"[ItemSpawn] Seed {seed}. Initialization failed: {exception}", this);
            }
        }

        private List<(WorldItem prefab, ItemSpawnPoint point)> BuildSpawnPlan(System.Random random)
        {
            if (items == null || items.Length == 0 || spawnPoints == null || spawnPoints.Length == 0)
                throw new InvalidOperationException("Configure item entries and spawn points.");

            var uniquePoints = new HashSet<ItemSpawnPoint>();
            var positions = new HashSet<Vector3>();
            var indoor = new List<ItemSpawnPoint>();
            var equipment = new Dictionary<ItemData, List<ItemSpawnPoint>>();

            foreach (ItemSpawnPoint point in spawnPoints)
            {
                if (point == null || !point.isActiveAndEnabled || point.gameObject.scene != gameObject.scene ||
                    !uniquePoints.Add(point) || !positions.Add(point.transform.position))
                    throw new InvalidOperationException("Missing, inactive, foreign or duplicate spawn point.");

                if (point.StartingEquipment == null)
                {
                    if (activeAnchor == null || Vector3.Distance(point.transform.position, activeAnchor.position) > 1.6f)
                        indoor.Add(point);
                }
                else
                {
                    if (!equipment.TryGetValue(point.StartingEquipment, out var points))
                    {
                        points = new List<ItemSpawnPoint>();
                        equipment.Add(point.StartingEquipment, points);
                    }
                    points.Add(point);
                }
            }

            for (int i = indoor.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (indoor[i], indoor[j]) = (indoor[j], indoor[i]);
            }

            var plan = new List<(WorldItem prefab, ItemSpawnPoint point)>();
            var itemIds = new HashSet<string>();
            var occupied = new List<Bounds>();
            int indoorUsed = 0;
            foreach (SpawnEntry entry in items)
            {
                if (entry == null || entry.item == null || entry.prefab == null || entry.quantity < 0 ||
                    entry.prefab.Data != entry.item || string.IsNullOrWhiteSpace(entry.item.ItemId) ||
                    !itemIds.Add(entry.item.ItemId) || entry.prefab.GetComponent<NetworkObject>() == null ||
                    !networkManager.NetworkConfig.Prefabs.Contains(entry.prefab.gameObject))
                    throw new InvalidOperationException("Invalid item entry or unregistered prefab: " + entry?.item);

                int quantity = entry.item.IsRitualItem
                    ? (entry.item == CurrentRitual.RequiredItem ? CurrentRitual.RequiredCount : 0)
                    : entry.quantity;
                List<ItemSpawnPoint> candidates;
                int start;
                if (entry.startingEquipment)
                {
                    equipment.TryGetValue(entry.item, out candidates);
                    equipment.Remove(entry.item);
                    start = 0;
                }
                else
                {
                    candidates = indoor;
                    start = indoorUsed;
                    if (quantity > indoor.Count - start)
                        throw new InvalidOperationException("Insufficient indoor spawn capacity.");
                    indoorUsed += quantity;
                }

                if (quantity == 0)
                    continue;

                if (candidates == null || quantity > candidates.Count)
                    throw new InvalidOperationException("Insufficient equipment markers for " + entry.item.name);

                var collider = entry.prefab.GetComponentInChildren<BoxCollider>();
                if (collider == null || collider.isTrigger || !collider.enabled)
                    throw new InvalidOperationException("Invalid item collider for " + entry.item.name);

                // Any indoor candidate must fit any configured indoor item.
                foreach (ItemSpawnPoint point in candidates)
                    CheckPlacement(entry.prefab, collider, point);

                for (int i = start; i < start + quantity; i++)
                {
                    ItemSpawnPoint point = candidates[i];
                    Bounds bounds = GetPlacementBounds(entry.prefab, collider, point);
                    foreach (Bounds other in occupied)
                    {
                        if (bounds.Intersects(other))
                            throw new InvalidOperationException("Overlapping item placement at " + point.Location);
                    }
                    occupied.Add(bounds);
                    plan.Add((entry.prefab, point));
                }
            }

            if (equipment.Count > 0)
                throw new InvalidOperationException("Starting equipment markers have no matching item entry.");

            return plan;
        }

        public bool EnsureCurrentRitualSupply()
        {
            return CurrentRitual != null && TryEnsureSupply(CurrentRitual, activeAnchor);
        }

        private bool TryPrepareNextRitual(RitualDefinition completed)
        {
            if (networkManager == null || !networkManager.IsServer || completed == null ||
                CurrentRitual != completed || nextRitual == null ||
                !RitualPlacement.TryFind(ritualAnchors, activeAnchor, new System.Random(),
                    out Transform newAnchor, out Vector3 position, out Quaternion rotation) ||
                !TryEnsureSupply(nextRitual, newAnchor))
                return false;

            if (activeCircle != null && activeCircle.IsSpawned)
                activeCircle.NetworkObject.Despawn();
            CurrentRitual = nextRitual;
            nextRitual = null;
            activeAnchor = newAnchor;
            SpawnCircle(position, rotation);
            foreach (var client in networkManager.ConnectedClientsList)
                if (client.PlayerObject != null && client.PlayerObject.TryGetComponent(out ThereIsNoGhostHere.Kam.BookReadingSession book))
                    book.ClearRuneResults();
            return true;
        }

        internal int GuideMapping => mainGlyph + fireItemGlyph * 3 + milkItemGlyph * 9 +
            fireActionGlyph * 27 + milkActionGlyph * 81;

        private void SpawnCircle(Vector3 position, Quaternion rotation)
        {
            activeCircle = Instantiate(ritualCirclePrefab, position, rotation);
            bool fire = CurrentRitual == sacredFire;
            activeCircle.Configure(mainGlyph, fire ? fireItemGlyph : milkItemGlyph,
                fire ? fireActionGlyph : milkActionGlyph, CurrentRitual.RequiredCount);
            activeCircle.ConfigureExecution(this, CurrentRitual, activeAnchor, fire);
            activeCircle.NetworkObject.CheckObjectVisibility = CanSeeRitual;
            activeCircle.NetworkObject.Spawn(destroyWithScene: true);
        }

        private bool CanSeeRitual(ulong clientId)
        {
            return networkManager.ConnectedClients.TryGetValue(clientId, out var client) &&
                RitualCircle.IsField(client.PlayerObject);
        }

        internal void RefreshRitualVisibility(ulong clientId)
        {
            if (!networkManager.IsServer || activeCircle == null || !activeCircle.IsSpawned)
                return;

            if (clientId == NetworkManager.ServerClientId)
            {
                activeCircle.RefreshLocalVisibility();
                return;
            }

            bool visible = activeCircle.NetworkObject.IsNetworkVisibleTo(clientId);
            bool allowed = CanSeeRitual(clientId);
            if (allowed && !visible)
                activeCircle.NetworkObject.NetworkShow(clientId);
            else if (!allowed && visible)
                activeCircle.NetworkObject.NetworkHide(clientId);
        }

        private bool TryEnsureSupply(RitualDefinition ritual, Transform reservedAnchor)
        {
            if (networkManager == null || !networkManager.IsServer || networkManager.ShutdownInProgress)
                return false;

            int missing = ritual.RequiredCount;
            foreach (NetworkObject item in spawnedItems)
                if (item != null && item.IsSpawned && item.TryGetComponent(out WorldItem worldItem) &&
                    worldItem.Data == ritual.RequiredItem)
                    missing--;

            if (missing <= 0)
                return true;

            SpawnEntry entry = Array.Find(items, candidate => candidate.item == ritual.RequiredItem);
            if (entry == null)
                return false;

            BoxCollider box = entry.prefab.GetComponentInChildren<BoxCollider>();
            if (box == null)
                return false;

            Physics.SyncTransforms();
            var candidates = new List<ItemSpawnPoint>(spawnPoints);
            var planned = new List<ItemSpawnPoint>();
            while (candidates.Count > 0 && planned.Count < missing)
            {
                int index = UnityEngine.Random.Range(0, candidates.Count);
                ItemSpawnPoint point = candidates[index];
                candidates.RemoveAt(index);
                if (point == null || !point.isActiveAndEnabled || point.StartingEquipment != null ||
                    (reservedAnchor != null && Vector3.Distance(point.transform.position, reservedAnchor.position) <= 1.6f))
                    continue;

                try { CheckPlacement(entry.prefab, box, point); }
                catch (InvalidOperationException) { continue; }

                Bounds bounds = GetPlacementBounds(entry.prefab, box, point);
                if (planned.Exists(other => GetPlacementBounds(entry.prefab, box, other).Intersects(bounds)))
                    continue;

                planned.Add(point);
            }

            if (planned.Count != missing)
                return false;

            foreach (ItemSpawnPoint point in planned)
            {
                WorldItem instance = Instantiate(entry.prefab, point.transform.position, point.transform.rotation);
                instance.MarkReplacement(ritual == CurrentRitual);
                spawnedItems.Add(instance.NetworkObject);
                instance.NetworkObject.Spawn(destroyWithScene: true);
            }

            return true;
        }

        private static Bounds GetPlacementBounds(WorldItem prefab, BoxCollider collider, ItemSpawnPoint point)
        {
            Matrix4x4 pose = Matrix4x4.TRS(point.transform.position, point.transform.rotation,
                prefab.transform.localScale);
            Matrix4x4 colliderPose = pose * prefab.transform.worldToLocalMatrix *
                collider.transform.localToWorldMatrix;
            Vector3 center = colliderPose.MultiplyPoint3x4(collider.center);
            Vector3 x = colliderPose.MultiplyVector(Vector3.right * collider.size.x * 0.5f);
            Vector3 y = colliderPose.MultiplyVector(Vector3.up * collider.size.y * 0.5f);
            Vector3 z = colliderPose.MultiplyVector(Vector3.forward * collider.size.z * 0.5f);
            Vector3 extents = new(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(center, extents * 2f);
        }

        private static void CheckPlacement(WorldItem prefab, BoxCollider collider, ItemSpawnPoint point)
        {
            Bounds bounds = GetPlacementBounds(prefab, collider, point);
            Vector3 bottom = new(bounds.center.x, bounds.min.y, bounds.center.z);
            if (!Physics.Raycast(bottom + Vector3.up * 0.04f, Vector3.down, out RaycastHit floor,
                    0.08f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                floor.normal.y < 0.99f)
                throw new InvalidOperationException("Expected a flat floor at " + point.Location);

            // Trim the bottom contact allowance so the supporting floor is not treated as an obstruction.
            Vector3 min = bounds.min + new Vector3(-0.03f, 0.015f, -0.03f);
            Vector3 max = bounds.max + new Vector3(0.03f, 0.03f, 0.03f);
            if (Physics.CheckBox((min + max) * 0.5f, (max - min) * 0.5f,
                    Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Obstructed item placement at " + point.Location);
        }
    }
}
