using ThereIsNoGhostHere.Items;
using ThereIsNoGhostHere.Player;
using Unity.Netcode;
using UnityEngine;

namespace ThereIsNoGhostHere.Rituals
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class RitualCircle : NetworkBehaviour
    {
        [SerializeField] private Transform visual;
        [SerializeField] private Material ringMaterial;
        [SerializeField] private Material hologramMaterial;
        [SerializeField] private float mainRotationSpeed = 15f;

        private readonly NetworkVariable<int> layout = new();
        private readonly NetworkVariable<int> occupancy = new();
        internal bool IsOccupied(int index) => (occupancy.Value & (1 << index)) != 0;
        internal void SetOccupied(int index, bool value) => occupancy.Value = value
            ? occupancy.Value | (1 << index) : occupancy.Value & ~(1 << index);
        private RitualSlot[] slots;
        private Transform main;
        private int initialLayout;
        public bool ActionStarted => Stage is not (RitualStage.Waiting or RitualStage.Ready);

        // Phase 7B can evaluate all three reported symbols without exposing the active combination.
        public bool MatchesRuneCombination(int mainRune, int itemRune, int actionRune) =>
            IsServer && IsSpawned && layout.Value >= 27 && mainRune >= 0 && mainRune < 3 &&
            itemRune >= 0 && itemRune < 3 && actionRune >= 0 && actionRune < 3 &&
            layout.Value % 3 == mainRune && layout.Value / 3 % 3 == itemRune &&
            layout.Value / 9 % 3 == actionRune;

        internal void Configure(int mainRune, int itemRune, int actionRune, int count)
        {
            initialLayout = mainRune + itemRune * 3 + actionRune * 9 + count * 27;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                layout.Value = initialLayout;
            layout.OnValueChanged += LayoutChanged;
            Build();
            presentation.OnValueChanged += OnPresentationChanged;
            RefreshExecutionVisuals();
        }

        public override void OnNetworkDespawn()
        {
            layout.OnValueChanged -= LayoutChanged;
            presentation.OnValueChanged -= OnPresentationChanged;
            if (IsServer && Active == this) Active = null;
            ClearVisual();
        }

        public static bool IsField(NetworkObject player) =>
            player != null && player.IsSpawned && player.IsPlayerObject &&
            player.TryGetComponent(out PlayerRoleController role) && role.IsField;

        internal void RefreshLocalVisibility()
        {
            var player = NetworkManager.LocalClient?.PlayerObject;
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = IsField(player);
        }

        private void LayoutChanged(int previous, int current)
        {
            Build();
            RefreshExecutionVisuals();
        }

        private void ClearVisual()
        {
            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                GameObject child = visual.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            slots = null;
            main = null;
        }

        private void Build()
        {
            ClearVisual();
            if (layout.Value < 27)
                return;

            int mainRune = layout.Value % 3;
            int itemRune = layout.Value / 3 % 3;
            int actionRune = layout.Value / 9 % 3;
            int count = layout.Value / 27;
            CreateRing("Circle", Vector3.zero, .88f);
            main = CreateGlyph("MainRune", Vector3.zero, mainRune, "M");
            CreateRing("ItemCircle", Vector3.left * .98f, .28f);
            CreateGlyph("ItemRune", Vector3.left * .98f, itemRune, "I");
            CreateRing("ActionCircle", Vector3.right * .98f, .28f);
            CreateGlyph("ActionRune", Vector3.right * .98f, actionRune, "A");
            slots = new RitualSlot[count];

            for (int i = 0; i < count; i++)
            {
                var slot = Child("ItemSlot_" + (i + 1), new Vector3((i - (count - 1) * .5f) * .62f, .13f, -.47f));
                CreateRing("SlotRing_" + (i + 1), slot.localPosition, .20f);
                var box = slot.gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(.56f, .32f, .54f);
                box.isTrigger = true;
                slots[i] = slot.gameObject.AddComponent<RitualSlot>();
                slots[i].Initialize(this, hologramMaterial, i);
            }

            RefreshLocalVisibility();
        }

        private Transform Child(string childName, Vector3 position)
        {
            var child = new GameObject(childName).transform;
            child.SetParent(visual, false);
            child.localPosition = position;
            return child;
        }

        private void CreateRing(string childName, Vector3 position, float radius)
        {
            var line = Child(childName, position + Vector3.up * .022f).gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = ringMaterial;
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.transform.localRotation = Quaternion.Euler(90, 0, 0);
            line.loop = true;
            line.widthMultiplier = .027f;
            line.positionCount = 40;
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * 2 * Mathf.PI / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius);
            }
        }

        private Transform CreateGlyph(string childName, Vector3 position, int index, string prefix)
        {
            Transform glyph = Child(childName, position + Vector3.up * .045f);
            glyph.localRotation = Quaternion.Euler(90, 0, 0);
            var text = glyph.gameObject.AddComponent<TextMesh>();
            text.text = prefix + (index + 1);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = .13f;
            text.fontSize = 45;
            text.color = new Color(.42f, .88f, 1f);
            return glyph;
        }

        private void Update()
        {
            UpdateExecution();
            if (main != null)
                main.Rotate(Vector3.forward, mainRotationSpeed * Time.deltaTime, Space.Self);
        }
    }
}
